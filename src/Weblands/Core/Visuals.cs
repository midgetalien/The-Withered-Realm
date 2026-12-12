using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BepInEx.Logging;
using UnityEngine;

namespace Weblands.Core
{
    // Shared visual helpers for ApplyVisuals, lifted from DuskwoodItems/DuskwoodTrees (behaviour unchanged),
    // plus CloneDonorMaterial (pattern: Let It Grow FarmAssetBundle.PickDonorMaterial). All of them only touch
    // the clone they are given, never the donor.
    internal static class Visuals
    {
        // Hides every renderer under root with renderer.enabled = false, never SetActive(false), so colliders,
        // effect anchors and Pickable hide-objects on the same GameObjects keep working.
        // disableLodGroups: also disable LODGroups (DuskwoodTrees does; DuskwoodItems does not).
        internal static void HideRenderers(GameObject root, bool disableLodGroups = false)
        {
            if (!root) throw new ArgumentNullException("root");
            if (disableLodGroups)
                foreach (LODGroup lod in root.GetComponentsInChildren<LODGroup>(true)) lod.enabled = false;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
        }

        // Instantiates model under root (or under root/childPath, e.g. "attach" for items), named "weblands_visual",
        // with an identity local transform. Throws if childPath is given and missing. Returns the instance.
        internal static GameObject AttachModel(GameObject root, GameObject model, string childPath = null)
        {
            if (!root) throw new ArgumentNullException("root");
            if (!model) throw new ArgumentNullException("model");

            Transform parent = root.transform;
            if (!string.IsNullOrEmpty(childPath))
            {
                parent = root.transform.Find(childPath);
                if (!parent) throw new InvalidOperationException(root.name + " has no child '" + childPath + "'.");
            }

            GameObject visual = UnityEngine.Object.Instantiate(model, parent);
            visual.name = "weblands_visual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            return visual;
        }

        // A new Material cloned from the donor material that uses shaderName, found by SHADER NAME across every
        // renderer and slot, never "the first renderer" (vanilla puts snow caps, 'Valheim/Snow Mesh', first).
        // Valheim shaders such as Custom/Creature cannot be Shader.Find-ed, so cloning is the way to get them.
        // The clone gets identity texture tiling (_MainTex_ST and friends) and no emission
        // (colour black, map null, _EMISSION off, GI flag EmissiveIsBlack). Throws if no material uses the shader.
        // Custom/Vegetation callers: that shader's emissive texture is _EmissiveTex, which this does not touch, and a
        // null emissive texture reads as white there. Set _EmissiveTex to a black texture yourself.
        internal static Material CloneDonorMaterial(GameObject donor, string shaderName)
        {
            if (!donor) throw new ArgumentNullException("donor");
            if (string.IsNullOrEmpty(shaderName)) throw new ArgumentException("shaderName is empty.");

            List<string> seen = new List<string>();
            foreach (Renderer renderer in donor.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (!material || !material.shader) continue;
                    string shader = material.shader.name;
                    if (shader == shaderName) return PrepareClone(material);
                    if (!seen.Contains(shader)) seen.Add(shader);
                }
            }

            throw new InvalidOperationException("No material on shader '" + shaderName + "' in " + donor.name
                + " (shaders found: " + (seen.Count == 0 ? "none" : string.Join(", ", seen.ToArray())) + ").");
        }

        // Clears _EmissionColor/_EmissionMap/_EMISSION only. Custom/Vegetation's _EmissiveTex is the caller's job
        // (set it to black): see CloneDonorMaterial.
        private static Material PrepareClone(Material source)
        {
            Material material = new Material(source) { name = source.name + "_weblands" };

            foreach (string prop in new[] { "_MainTex", "_BumpMap", "_NormalMap", "_EmissionMap" })
            {
                if (!material.HasProperty(prop)) continue;
                material.SetTextureScale(prop, Vector2.one);
                material.SetTextureOffset(prop, Vector2.zero);
            }

            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
            if (material.HasProperty("_EmissionMap")) material.SetTexture("_EmissionMap", null);
            material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            return material;
        }

        // Removes, from the clone only, every effect whose prefab name contains one of markers (case-insensitive),
        // across every EffectList field of every component. Assigns new arrays, never edits the donor's in place.
        // log (optional): one line per effect list, as DuskwoodTrees logs it.
        internal static void StripDonorEffects(GameObject clone, string[] markers, ManualLogSource log = null)
        {
            if (!clone) throw new ArgumentNullException("clone");
            if (markers == null || markers.Length == 0) return;

            int removedTotal = 0;
            foreach (Component c in clone.GetComponentsInChildren<Component>(true))
            {
                if (!c) continue;
                foreach (FieldInfo f in c.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (f.FieldType != typeof(EffectList)) continue;
                    EffectList list = f.GetValue(c) as EffectList;
                    if (list == null || list.m_effectPrefabs == null || list.m_effectPrefabs.Length == 0) continue;

                    List<EffectList.EffectData> keep = new List<EffectList.EffectData>();
                    List<string> removed = new List<string>();
                    List<string> kept = new List<string>();
                    foreach (EffectList.EffectData effect in list.m_effectPrefabs)
                    {
                        string name = effect != null && effect.m_prefab ? effect.m_prefab.name : "<none>";
                        if (effect != null && effect.m_prefab && Matches(name, markers)) removed.Add(name);
                        else { keep.Add(effect); kept.Add(name); }
                    }

                    if (removed.Count > 0) list.m_effectPrefabs = keep.ToArray();
                    removedTotal += removed.Count;
                    if (log != null)
                        log.LogInfo("Weblands effects [" + clone.name + "] " + PathOf(clone.transform, c.transform) + "."
                            + c.GetType().Name + "." + f.Name
                            + ": removed [" + string.Join(", ", removed.ToArray()) + "], kept [" + string.Join(", ", kept.ToArray()) + "]");
                }
            }
            if (log != null) log.LogInfo("Weblands effects [" + clone.name + "] total removed=" + removedTotal);
        }

        private static bool Matches(string prefabName, string[] markers)
        {
            foreach (string marker in markers)
                if (!string.IsNullOrEmpty(marker) && prefabName.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // Logs every child path with its active flag, layer, local transform and components (colliders, rigidbodies,
        // and the fields of TreeBase/TreeLog/Destructible/DropOnDestroyed). Never throws.
        internal static void Dump(string label, GameObject prefab, ManualLogSource log)
        {
            if (log == null) return;
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("=== DUMP " + label + " (" + prefab.name + ") ===");
                foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
                {
                    sb.Append(PathOf(prefab.transform, t))
                      .Append(" active=").Append(t.gameObject.activeSelf)
                      .Append(" layer=").Append(t.gameObject.layer)
                      .Append(" lpos=").Append(t.localPosition)
                      .Append(" lrot=").Append(t.localEulerAngles)
                      .Append(" lscale=").Append(t.localScale);
                    foreach (Component c in t.GetComponents<Component>())
                    {
                        if (c is Transform) continue;
                        if (!c) { sb.Append(" [<missing script>]"); continue; }
                        sb.Append(" [").Append(c.GetType().Name);
                        DescribeComponent(c, sb);
                        sb.Append(']');
                    }
                    sb.AppendLine();
                }
                log.LogInfo(sb.ToString());
            }
            catch (Exception ex)
            {
                log.LogWarning("Dump failed for " + label + ": " + ex.Message);
            }
        }

        private static void DescribeComponent(Component c, StringBuilder sb)
        {
            Rigidbody rb = c as Rigidbody;
            CapsuleCollider capsule = c as CapsuleCollider;
            BoxCollider box = c as BoxCollider;
            Collider collider = c as Collider;

            if (rb != null)
            {
                sb.Append(" mass=").Append(rb.mass)
                  .Append(" linearDamping=").Append(rb.linearDamping)
                  .Append(" angularDamping=").Append(rb.angularDamping)
                  .Append(" kinematic=").Append(rb.isKinematic)
                  .Append(" gravity=").Append(rb.useGravity)
                  .Append(" constraints=").Append(rb.constraints);
            }
            else if (capsule != null)
            {
                sb.Append(" enabled=").Append(capsule.enabled)
                  .Append(" trigger=").Append(capsule.isTrigger)
                  .Append(" dir=").Append(capsule.direction)
                  .Append(" radius=").Append(capsule.radius)
                  .Append(" height=").Append(capsule.height)
                  .Append(" center=").Append(capsule.center);
            }
            else if (box != null)
            {
                sb.Append(" enabled=").Append(box.enabled)
                  .Append(" trigger=").Append(box.isTrigger)
                  .Append(" size=").Append(box.size)
                  .Append(" center=").Append(box.center);
            }
            else if (collider != null)
            {
                sb.Append(" enabled=").Append(collider.enabled)
                  .Append(" trigger=").Append(collider.isTrigger)
                  .Append(" bounds=").Append(collider.bounds.size);
            }
            else if (c is TreeBase || c is TreeLog || c is Destructible || c is DropOnDestroyed)
            {
                foreach (FieldInfo f in c.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    object value;
                    try { value = f.GetValue(c); }
                    catch { value = "<unreadable>"; }
                    sb.Append(' ').Append(f.Name).Append('=').Append(FormatValue(value));
                }
            }
        }

        private static string FormatValue(object value)
        {
            if (value == null) return "null";
            Transform transform = value as Transform;
            if (transform != null)
                return transform.name + "@" + transform.localPosition + "/" + transform.localEulerAngles;
            UnityEngine.Object unityObject = value as UnityEngine.Object;
            if (unityObject != null) return unityObject.name;
            DropTable table = value as DropTable;
            if (table != null)
                return "DropTable(drops=" + (table.m_drops == null ? 0 : table.m_drops.Count)
                    + ",min=" + table.m_dropMin + ",max=" + table.m_dropMax + ")";
            EffectList effects = value as EffectList;
            if (effects != null)
            {
                if (effects.m_effectPrefabs == null || effects.m_effectPrefabs.Length == 0) return "EffectList(0)";
                StringBuilder names = new StringBuilder("EffectList(").Append(effects.m_effectPrefabs.Length).Append(": ");
                for (int i = 0; i < effects.m_effectPrefabs.Length; i++)
                {
                    EffectList.EffectData entry = effects.m_effectPrefabs[i];
                    if (i > 0) names.Append(", ");
                    names.Append(entry != null && entry.m_prefab ? entry.m_prefab.name : "<none>");
                }
                return names.Append(')').ToString();
            }
            if (value is string) return (string)value;
            IEnumerable list = value as IEnumerable;
            if (list != null)
            {
                StringBuilder sb = new StringBuilder("[");
                int n = 0;
                foreach (object item in list)
                {
                    if (n++ >= 8) { sb.Append(", ..."); break; }
                    if (n > 1) sb.Append(", ");
                    sb.Append(FormatValue(item));
                }
                return sb.Append(']').ToString();
            }
            return value.ToString();
        }

        private static string PathOf(Transform root, Transform node)
        {
            if (node == root) return root.name;
            string path = node.name;
            for (Transform t = node.parent; t != null && t != root; t = t.parent)
                path = t.name + "/" + path;
            return root.name + "/" + path;
        }
    }
}
