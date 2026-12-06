using UnityEngine;

namespace EngagedProductions.Horses
{
    /// <summary>
    /// Animates the code-built horse: walk / trot / gallop leg cycles, body bob, head nod,
    /// grazing when idle, tail swish. Runs on every client from how fast the horse actually moves,
    /// so it looks right for riders and onlookers alike. Also gives each horse its coat color.
    /// </summary>
    internal class HorseVisual : MonoBehaviour
    {
        // Set by HorseContent when the materials are made.
        internal static Material BaseCoat, BaseMane;

        private struct Coat { public Color Body, Mane; public Coat(Color b, Color m) { Body = b; Mane = m; } }
        private static readonly Coat[] Coats =
        {
            new Coat(new Color(.45f, .26f, .13f), new Color(.06f, .05f, .05f)), // bay
            new Coat(new Color(.58f, .30f, .14f), new Color(.45f, .22f, .10f)), // chestnut
            new Coat(new Color(.09f, .08f, .08f), new Color(.04f, .04f, .04f)), // black
            new Coat(new Color(.62f, .62f, .60f), new Color(.32f, .32f, .32f)), // grey
            new Coat(new Color(.88f, .86f, .82f), new Color(.80f, .78f, .74f)), // white
            new Coat(new Color(.82f, .66f, .38f), new Color(.95f, .90f, .80f)), // palomino
            new Coat(new Color(.66f, .52f, .36f), new Color(.08f, .07f, .06f)), // dun
            new Coat(new Color(.33f, .20f, .12f), new Color(.10f, .07f, .05f)), // dark bay
        };

        private Transform _body, _neck, _head, _tail;
        private Transform[] _upper = new Transform[4], _lower = new Transform[4];
        private Quaternion _bodyRest, _neckRest, _headRest, _tailRest;
        private Quaternion[] _upperRest = new Quaternion[4], _lowerRest = new Quaternion[4];
        private Vector3 _bodyPos;

        private Vector3 _lastPos;
        private float _speed, _phase, _amp, _bob;
        private float _grazeTimer, _graze, _grazeTarget;

        // Leg order: FL, FR, HL, HR
        private static readonly float[] WalkOffsets = { 0f, .5f, .75f, .25f };
        private static readonly float[] TrotOffsets = { 0f, .5f, .5f, 0f };
        private static readonly float[] GallopOffsets = { .5f, .6f, 0f, .1f };

        private void Awake()
        {
            Transform model = transform.Find(HorseModel.ModelName);
            if (model == null) { enabled = false; return; }
            _body = model.Find("Body");
            _neck = _body.Find("Neck");
            _head = _neck.Find("Head");
            _tail = _body.Find("Tail");
            string[] legs = { "LegFL", "LegFR", "LegHL", "LegHR" };
            for (int i = 0; i < 4; i++)
            {
                _upper[i] = model.Find(legs[i]);
                _lower[i] = _upper[i].Find(legs[i] + "_Low");
                _upperRest[i] = _upper[i].localRotation;
                _lowerRest[i] = _lower[i].localRotation;
            }
            _bodyRest = _body.localRotation; _bodyPos = _body.localPosition;
            _neckRest = _neck.localRotation; _headRest = _head.localRotation; _tailRest = _tail.localRotation;
            _lastPos = transform.position;
            _grazeTimer = Random.Range(4f, 12f);
        }

        private void Start() => ApplyCoat();

        private Material _coatMat, _maneMat;

        /// <summary>Same default coat on every client: from the horse's network id.</summary>
        internal static int DefaultCoat(ZDO zdo) => zdo == null ? 0 : Mathf.Abs(zdo.m_uid.GetHashCode()) % Coats.Length;

        /// <summary>Colors this horse from its saved coat (EPH_Coat), set the first time the horse is seen.</summary>
        internal void ApplyCoat()
        {
            if (BaseCoat == null) return;
            int index = Mathf.Abs(GetInstanceID()) % Coats.Length;
            ZNetView nview = GetComponent<ZNetView>();
            if (nview != null && nview.IsValid())
            {
                ZDO zdo = nview.GetZDO();
                index = zdo.GetInt(Stables.Stable.KeyCoat, -1);
                if (index < 0)
                {
                    index = DefaultCoat(zdo);
                    if (nview.IsOwner()) zdo.Set(Stables.Stable.KeyCoat, index);
                }
            }
            Coat coat = Coats[Mathf.Clamp(index, 0, Coats.Length - 1)];

            if (_coatMat == null)
            {
                _coatMat = new Material(BaseCoat);
                _maneMat = new Material(BaseMane);
                foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterial == BaseCoat) r.sharedMaterial = _coatMat;
                    else if (r.sharedMaterial == BaseMane) r.sharedMaterial = _maneMat;
                }
            }
            Tint(_coatMat, coat.Body);
            Tint(_maneMat, coat.Mane);
            _appliedCoat = index;
        }

        private int _appliedCoat = -1;
        private float _nextCoatCheck;

        /// <summary>Solid color that works whether the shader reads _Color, _MainTex, or both.</summary>
        internal static void Tint(Material m, Color c)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "EP_HorseColor" };
            tex.SetPixels(new[] { c, c, c, c });
            tex.Apply();
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (Time.time > _nextCoatCheck)
            {
                _nextCoatCheck = Time.time + 3f;
                ZNetView nv = GetComponent<ZNetView>();
                if (nv != null && nv.IsValid() && nv.GetZDO().GetInt(Stables.Stable.KeyCoat, -1) is int c && c >= 0 && c != _appliedCoat)
                    ApplyCoat();
            }

            Vector3 delta = transform.position - _lastPos;
            _lastPos = transform.position;
            delta.y = 0f;
            float instant = delta.magnitude / dt;
            if (instant > 30f) instant = 0f; // teleport / spawn
            _speed = Mathf.Lerp(_speed, instant, 1f - Mathf.Exp(-6f * dt));

            float[] offsets; float stride, targetAmp, bobAmp, knee;
            if (_speed < 0.25f) { offsets = WalkOffsets; stride = 1.6f; targetAmp = 0f; bobAmp = 0f; knee = 0f; }
            else if (_speed < 3.8f) { offsets = WalkOffsets; stride = 1.6f; targetAmp = 20f; bobAmp = .015f; knee = 35f; }
            else if (_speed < 8.5f) { offsets = TrotOffsets; stride = 2.6f; targetAmp = 28f; bobAmp = .05f; knee = 55f; }
            else { offsets = GallopOffsets; stride = 4.6f; targetAmp = 38f; bobAmp = .08f; knee = 75f; }

            _amp = Mathf.Lerp(_amp, targetAmp, 1f - Mathf.Exp(-5f * dt));
            _bob = Mathf.Lerp(_bob, bobAmp, 1f - Mathf.Exp(-5f * dt));
            _phase = (_phase + Mathf.Max(_speed, 0.4f) / stride * dt) % 1f;
            float moving = Mathf.Clamp01(_amp / 20f);

            for (int i = 0; i < 4; i++)
            {
                float a = (_phase + offsets[i]) * Mathf.PI * 2f;
                float swing = -_amp * Mathf.Sin(a);                     // negative = forward
                float lift = Mathf.Max(0f, Mathf.Cos(a)) * knee * moving; // fold while the leg travels forward
                _upper[i].localRotation = _upperRest[i] * Quaternion.Euler(swing, 0f, 0f);
                _lower[i].localRotation = _lowerRest[i] * Quaternion.Euler(i < 2 ? lift : lift * 0.7f, 0f, 0f);
            }

            float step = _phase * Mathf.PI * 4f;
            bool gallop = _speed >= 8.5f;
            _body.localPosition = _bodyPos + Vector3.up * (_bob * Mathf.Abs(Mathf.Sin(step)));
            _body.localRotation = _bodyRest * Quaternion.Euler(gallop ? 4f * Mathf.Sin(_phase * Mathf.PI * 2f) : 0f, 0f, 0f);

            // Grazing: now and then, when standing still, the head goes down for a while.
            if (moving < 0.05f)
            {
                _grazeTimer -= dt;
                if (_grazeTimer <= 0f)
                {
                    _grazeTarget = _grazeTarget > 0.5f ? 0f : 1f;
                    _grazeTimer = _grazeTarget > 0.5f ? Random.Range(4f, 9f) : Random.Range(6f, 16f);
                }
            }
            else _grazeTarget = 0f;
            _graze = Mathf.MoveTowards(_graze, _grazeTarget, dt * 0.8f);

            float nod = Mathf.Sin(step) * (gallop ? 7f : 4f) * moving;
            float breathe = Mathf.Sin(Time.time * 1.4f) * 1.2f;
            _neck.localRotation = _neckRest * Quaternion.Euler(nod + breathe + _graze * 62f, 0f, 0f);
            _head.localRotation = _headRest * Quaternion.Euler(_graze * 22f - nod * 0.5f, 0f, 0f);

            float swish = Mathf.Sin(Time.time * 1.3f) * 14f * (1f - moving) + Mathf.Sin(Time.time * 6f) * 3f * moving;
            _tail.localRotation = _tailRest * Quaternion.Euler(14f * moving, swish, 0f);
        }
    }
}
