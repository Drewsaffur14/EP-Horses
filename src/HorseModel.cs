using UnityEngine;

namespace EngagedProductions.Horses
{
    /// <summary>
    /// The EP horse, modelled in code (meters, +Z forward, Y up, feet on y=0).
    /// About 1.55 m at the withers, 2.3 m nose to tail, like a real riding horse.
    /// Each moving part is its own child object ("bone") so HorseVisual can animate it.
    /// Parts using the Coat / Mane materials are recolored per horse by HorseVisual.
    /// </summary>
    internal static class HorseModel
    {
        public class Mats
        {
            public Material Coat, Mane, Hoof, Dark, Leather, Blanket, Metal;
        }

        public const string ModelName = "EP_HorseModel";

        public static Transform Build(Transform root, Mats m)
        {
            var model = new GameObject(ModelName);
            model.layer = root.gameObject.layer;
            model.transform.SetParent(root, false);
            Transform mt = model.transform;
            Vector3 origin = Vector3.zero;

            // ------------------------------------------------ body (barrel)
            Vector3 bodyPivot = new Vector3(0, 1.22f, 0);
            Mesh body = new MeshKit(bodyPivot).Loft(
                new[] { V(0, 1.30f, -0.90f), V(0, 1.28f, -0.78f), V(0, 1.26f, -0.50f), V(0, 1.21f, -0.10f),
                        V(0, 1.22f, 0.30f), V(0, 1.28f, 0.60f), V(0, 1.36f, 0.80f) },
                new[] { R(.10f, .12f), R(.26f, .30f), R(.32f, .36f), R(.33f, .37f), R(.33f, .37f), R(.28f, .36f), R(.17f, .25f) },
                10).Build("EP_HorseBody");
            GameObject bodyGo = MeshKit.Part(mt, origin, "Body", body, m.Coat, bodyPivot);
            Transform bodyT = bodyGo.transform;

            // ------------------------------------------------ neck, mane, head
            Vector3 neckPivot = new Vector3(0, 1.40f, 0.62f);
            Mesh neck = new MeshKit(neckPivot).Loft(
                new[] { V(0, 1.36f, 0.56f), V(0, 1.62f, 0.84f), V(0, 1.86f, 1.00f), V(0, 1.99f, 1.08f) },
                new[] { R(.17f, .28f), R(.14f, .22f), R(.12f, .16f), R(.11f, .13f) }, 8).Build("EP_HorseNeck");
            Transform neckT = MeshKit.Part(bodyT, bodyPivot, "Neck", neck, m.Coat, neckPivot).transform;

            Mesh mane = new MeshKit(neckPivot).Loft(
                new[] { V(0, 1.60f, 0.52f), V(0, 1.84f, 0.78f), V(0, 2.04f, 0.95f), V(0, 2.12f, 1.04f) },
                new[] { R(.035f, .07f), R(.04f, .10f), R(.04f, .09f), R(.03f, .05f) }, 4).Build("EP_HorseMane");
            MeshKit.Part(neckT, neckPivot, "Mane", mane, m.Mane, neckPivot);

            Vector3 headPivot = new Vector3(0, 1.98f, 1.08f);
            Mesh head = new MeshKit(headPivot).Loft(
                new[] { V(0, 2.04f, 1.04f), V(0, 1.96f, 1.17f), V(0, 1.81f, 1.34f), V(0, 1.71f, 1.46f), V(0, 1.67f, 1.51f) },
                new[] { R(.10f, .12f), R(.12f, .15f), R(.09f, .11f), R(.08f, .09f), R(.05f, .05f) }, 8).Build("EP_HorseHead");
            Transform headT = MeshKit.Part(neckT, neckPivot, "Head", head, m.Coat, headPivot).transform;

            var dark = new MeshKit(headPivot)
                .Loft(new[] { V(0, 1.73f, 1.44f), V(0, 1.67f, 1.52f) }, new[] { R(.083f, .093f), R(.05f, .05f) }, 8) // muzzle
                .Box(V(0.115f, 1.97f, 1.17f), V(0.03f, 0.04f, 0.05f))   // eyes
                .Box(V(-0.115f, 1.97f, 1.17f), V(0.03f, 0.04f, 0.05f));
            MeshKit.Part(headT, headPivot, "Muzzle", dark.Build("EP_HorseMuzzle"), m.Dark, headPivot);

            var ears = new MeshKit(headPivot)
                .Loft(new[] { V(0.06f, 2.07f, 1.07f), V(0.08f, 2.22f, 1.03f) }, new[] { R(.035f, .025f), R(.006f, .006f) }, 4)
                .Loft(new[] { V(-0.06f, 2.07f, 1.07f), V(-0.08f, 2.22f, 1.03f) }, new[] { R(.035f, .025f), R(.006f, .006f) }, 4);
            MeshKit.Part(headT, headPivot, "Ears", ears.Build("EP_HorseEars"), m.Coat, headPivot);

            Mesh forelock = new MeshKit(headPivot).Loft(
                new[] { V(0, 2.10f, 1.06f), V(0, 2.04f, 1.14f), V(0, 1.97f, 1.18f) },
                new[] { R(.05f, .02f), R(.05f, .02f), R(.02f, .01f) }, 4).Build("EP_HorseForelock");
            MeshKit.Part(headT, headPivot, "Forelock", forelock, m.Mane, headPivot);

            var eye = new GameObject("Eye");
            eye.transform.SetParent(headT, false);
            eye.transform.localPosition = V(0, 1.98f, 1.25f) - headPivot;

            // ------------------------------------------------ tail
            Vector3 tailPivot = new Vector3(0, 1.34f, -0.86f);
            Mesh tail = new MeshKit(tailPivot).Loft(
                new[] { V(0, 1.36f, -0.84f), V(0, 1.22f, -0.98f), V(0, 0.96f, -1.03f), V(0, 0.72f, -1.01f), V(0, 0.58f, -0.98f) },
                new[] { R(.06f, .06f), R(.09f, .08f), R(.11f, .07f), R(.08f, .05f), R(.02f, .02f) }, 6).Build("EP_HorseTail");
            MeshKit.Part(bodyT, bodyPivot, "Tail", tail, m.Mane, tailPivot);

            // ------------------------------------------------ legs (children of the model so body bob doesn't lift the hooves)
            BuildLeg(mt, "LegFL", 0.17f, true, m);
            BuildLeg(mt, "LegFR", -0.17f, true, m);
            BuildLeg(mt, "LegHL", 0.17f, false, m);
            BuildLeg(mt, "LegHR", -0.17f, false, m);

            return mt;
        }

        private static void BuildLeg(Transform model, string name, float x, bool front, Mats m)
        {
            Vector3 hip, knee;
            Mesh upper, lower, hoof;
            if (front)
            {
                hip = V(x, 1.12f, 0.55f);
                knee = V(x, 0.56f, 0.55f);
                upper = new MeshKit(hip).Loft(
                    new[] { V(x, 1.18f, 0.55f), V(x, 0.86f, 0.57f), V(x, 0.55f, 0.55f) },
                    new[] { R(.11f, .16f), R(.075f, .10f), R(.06f, .07f) }, 6).Build("EP_HorseLegUpF");
            }
            else
            {
                hip = V(x, 1.20f, -0.60f);
                knee = V(x, 0.60f, -0.67f);
                upper = new MeshKit(hip).Loft(
                    new[] { V(x, 1.28f, -0.58f), V(x, 0.92f, -0.50f), V(x, 0.59f, -0.67f) },
                    new[] { R(.13f, .22f), R(.10f, .14f), R(.06f, .08f) }, 6).Build("EP_HorseLegUpH");
            }
            Vector3 foot = V(x, 0.12f, knee.z + 0.03f);
            lower = new MeshKit(knee).Loft(
                new[] { knee + V(0, 0.02f, 0), V(x, 0.22f, knee.z + 0.01f), foot },
                new[] { R(.055f, .065f), R(.042f, .048f), R(.05f, .06f) }, 6).Build("EP_HorseLegLow");
            hoof = new MeshKit(knee).Loft(
                new[] { foot, V(x, 0f, foot.z + 0.01f) },
                new[] { R(.058f, .065f), R(.075f, .082f) }, 6).Build("EP_HorseHoof");

            Transform upperT = MeshKit.Part(model, Vector3.zero, name, upper, m.Coat, hip).transform;
            Transform lowerT = MeshKit.Part(upperT, hip, name + "_Low", lower, m.Coat, knee).transform;
            MeshKit.Part(lowerT, knee, name + "_Hoof", hoof, m.Hoof, knee);
        }

        /// <summary>
        /// Saddle, blanket (EP green) and stirrups, built under <paramref name="saddleRoot"/>, which sits on
        /// the horse's back at model point (0, 1.57, 0.05). Returns the rider attach point.
        /// </summary>
        public static Transform BuildSaddle(Transform saddleRoot, Mats m)
        {
            Vector3 p = new Vector3(0, 1.57f, 0.05f);

            Mesh blanket = new MeshKit(p).Loft(
                new[] { V(0, 1.565f, -0.32f), V(0, 1.575f, 0.05f), V(0, 1.57f, 0.38f) },
                new[] { R(.37f, .04f), R(.38f, .045f), R(.36f, .04f) }, 8).Build("EP_SaddleBlanket");
            MeshKit.Part(saddleRoot, p, "Blanket", blanket, m.Blanket, p);

            var seat = new MeshKit(p)
                .Loft(new[] { V(0, 1.63f, -0.22f), V(0, 1.62f, 0.02f), V(0, 1.64f, 0.26f) },
                      new[] { R(.20f, .05f), R(.22f, .05f), R(.17f, .06f) }, 8)
                .Loft(new[] { V(0, 1.64f, 0.24f), V(0, 1.78f, 0.29f) }, new[] { R(.05f, .05f), R(.035f, .035f) }, 6) // horn
                .Loft(new[] { V(0, 1.64f, -0.20f), V(0, 1.74f, -0.26f) }, new[] { R(.16f, .03f), R(.15f, .03f) }, 6) // cantle
                .Box(V(0.33f, 1.30f, 0.05f), V(0.02f, 0.5f, 0.05f))   // straps
                .Box(V(-0.33f, 1.30f, 0.05f), V(0.02f, 0.5f, 0.05f));
            MeshKit.Part(saddleRoot, p, "Seat", seat.Build("EP_SaddleSeat"), m.Leather, p);

            var irons = new MeshKit(p)
                .Box(V(0.34f, 1.03f, 0.05f), V(0.04f, 0.04f, 0.14f))
                .Box(V(-0.34f, 1.03f, 0.05f), V(0.04f, 0.04f, 0.14f));
            MeshKit.Part(saddleRoot, p, "Stirrups", irons.Build("EP_SaddleIrons"), m.Metal, p);

            var attach = new GameObject("RiderAttach");
            attach.transform.SetParent(saddleRoot, false);
            attach.transform.localPosition = V(0, 1.66f, -0.02f) - p;
            return attach.transform;
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Vector2 R(float x, float y) => new Vector2(x, y);
    }
}
