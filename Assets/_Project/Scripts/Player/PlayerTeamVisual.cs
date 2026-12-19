using UnityEngine;

namespace QBLASTER.Player
{
    /// <summary>
    /// Blue/Red model swap on the single existing skeleton and Animator (Migration.md 3.5).
    /// Only meshes and materials change, so bone transforms, the Animator state/time and the
    /// WeaponSocket under hand.r are preserved. No negative scale is used for either team.
    /// </summary>
    public sealed class PlayerTeamVisual : MonoBehaviour
    {
        [SerializeField] private SkinnedMeshRenderer[] renderers;
        [SerializeField] private Mesh[] blueMeshes;
        [SerializeField] private Mesh[] redMeshes;
        [SerializeField] private Material blueMaterial;
        [SerializeField] private Material redMaterial;

        public string AppliedTeam { get; private set; } = string.Empty;
        public int RendererCount => renderers != null ? renderers.Length : 0;
        public Material BlueMaterial => blueMaterial;
        public Material RedMaterial => redMaterial;

        public void Configure(
            SkinnedMeshRenderer[] renderers,
            Mesh[] blueMeshes,
            Mesh[] redMeshes,
            Material blueMaterial,
            Material redMaterial)
        {
            this.renderers = renderers;
            this.blueMeshes = blueMeshes;
            this.redMeshes = redMeshes;
            this.blueMaterial = blueMaterial;
            this.redMaterial = redMaterial;
        }

        public SkinnedMeshRenderer GetRenderer(int index)
        {
            return renderers != null && index >= 0 && index < renderers.Length ? renderers[index] : null;
        }

        public Mesh GetTeamMesh(string team, int index)
        {
            Mesh[] source = team == PlayerTuning.TeamRed ? redMeshes : blueMeshes;
            return source != null && index >= 0 && index < source.Length ? source[index] : null;
        }

        public Material GetTeamMaterial(string team)
        {
            return team == PlayerTuning.TeamRed ? redMaterial : blueMaterial;
        }

        public void ApplyTeam(string team)
        {
            if (team != PlayerTuning.TeamBlue && team != PlayerTuning.TeamRed)
            {
                return;
            }

            if (renderers == null)
            {
                AppliedTeam = team;
                return;
            }

            bool red = team == PlayerTuning.TeamRed;
            Mesh[] meshes = red ? redMeshes : blueMeshes;
            Material material = red ? redMaterial : blueMaterial;
            if (meshes == null || meshes.Length != renderers.Length)
            {
                Debug.LogError($"[PlayerTeamVisual] Mesh set for team '{team}' does not match {renderers.Length} renderers.");
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                SkinnedMeshRenderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                if (meshes[i] != null)
                {
                    renderer.sharedMesh = meshes[i];
                }

                if (material != null)
                {
                    renderer.sharedMaterial = material;
                }
            }

            AppliedTeam = team;
        }
    }
}
