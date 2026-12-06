using System;
using System.Reflection;
using UnityEngine;
using Logger = Jotunn.Logger;
using Object = UnityEngine.Object;

namespace EngagedProductions.Horses
{
    /// <summary>
    /// Copies settings between Valheim components by reflection. Field names Valheim might rename are
    /// set by name with a warning instead of a hard compile dependency.
    /// </summary>
    internal static class Reflect
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public |
                                           BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        /// <summary>
        /// Copies every field from src to dst (walking base classes down to MonoBehaviour).
        /// References that point inside <paramref name="srcRoot"/> (another creature's bones, colliders,
        /// components) are remapped to the same component type on <paramref name="dstRoot"/>, or cleared.
        /// </summary>
        public static void CopyComponent(Component src, Component dst, GameObject srcRoot, GameObject dstRoot)
        {
            if (src == null || dst == null) return;
            for (Type t = src.GetType(); t != null && t != typeof(MonoBehaviour) && t != typeof(Behaviour); t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(Flags))
                {
                    if (f.IsLiteral || f.IsInitOnly) continue;
                    object value = f.GetValue(src);
                    f.SetValue(dst, Remap(value, f.FieldType, srcRoot, dstRoot));
                }
            }
        }

        private static object Remap(object value, Type fieldType, GameObject srcRoot, GameObject dstRoot)
        {
            if (srcRoot == null) return value;
            if (value is Component c && c != null && IsInside(c.transform, srcRoot))
            {
                if (c is Transform) return null; // bones/attach points: set explicitly afterwards
                Component mapped = dstRoot.GetComponentInChildren(c.GetType(), true);
                return mapped;
            }
            if (value is GameObject go && go != null && IsInside(go.transform, srcRoot)) return null;
            return value;
        }

        private static bool IsInside(Transform t, GameObject root)
        {
            for (Transform p = t; p != null; p = p.parent)
                if (p == root.transform) return true;
            return false;
        }

        /// <summary>Sets a field by name if it exists (on the type or any base type).</summary>
        public static bool Set(object target, string field, object value)
        {
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(field, Flags);
                if (f == null) continue;
                try { f.SetValue(target, value); return true; }
                catch (Exception e) { Logger.LogWarning($"Couldn't set {t.Name}.{field}: {e.Message}"); return false; }
            }
            Logger.LogWarning($"Field {target.GetType().Name}.{field} not found (Valheim update?).");
            return false;
        }

        public static T Get<T>(object target, string field) where T : class
        {
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(field, Flags);
                if (f != null) return f.GetValue(target) as T;
            }
            return null;
        }

        public static T GetValue<T>(object target, string field, T fallback)
        {
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(field, Flags);
                if (f != null && f.GetValue(target) is T v) return v;
            }
            return fallback;
        }

        public static void DestroyAll<T>(GameObject go) where T : Component
        {
            foreach (T c in go.GetComponentsInChildren<T>(true)) Object.DestroyImmediate(c);
        }
    }
}
