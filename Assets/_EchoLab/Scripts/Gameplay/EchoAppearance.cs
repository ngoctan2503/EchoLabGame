using System.Collections.Generic;
using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>Retains the technician's texture details under each temporal tint.</summary>
    public sealed class EchoAppearance : MonoBehaviour
    {
        private readonly List<Material> ownedMaterials = new List<Material>();

        public void Apply(Material palette)
        {
            var cache = new Dictionary<Material, Material>();
            foreach (var renderer in GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material source = materials[i];
                    if (source == null) { materials[i] = palette; continue; }
                    if (!cache.TryGetValue(source, out Material echo))
                    {
                        echo = new Material(palette) { name = source.name + " • Echo" };
                        if (source.HasProperty("_BaseMap")) echo.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
                        if (source.HasProperty("_BaseColor")) echo.SetColor("_SurfaceColor", source.GetColor("_BaseColor"));
                        if (source.HasProperty("_BumpMap")) echo.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
                        if (source.HasProperty("_OpacityMap")) echo.SetTexture("_OpacityMap", source.GetTexture("_OpacityMap"));
                        if (source.HasProperty("_Cutoff")) echo.SetFloat("_Cutoff", source.GetFloat("_Cutoff"));
                        if (source.HasProperty("_Cull")) echo.SetFloat("_Cull", source.GetFloat("_Cull"));
                        cache.Add(source, echo);
                        ownedMaterials.Add(echo);
                    }
                    materials[i] = echo;
                }
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void OnDestroy()
        {
            foreach (var material in ownedMaterials) if (material != null) Destroy(material);
        }
    }
}
