using System.Collections.Generic;
using UnityEngine;

namespace SoloLeveling.Visuals
{
    /// <summary>
    /// Renders 180+ low-poly silhouetted medieval spectators in the Colosseum stands
    /// using Graphics.DrawMeshInstanced (4 draw calls total!) with subtle cheering/idle bobbing.
    /// </summary>
    public class ArenaCrowdRenderer : MonoBehaviour
    {
        public Material[] tunicMaterials;
        public int totalBays = 20;
        public float innerStandRadius = 22.1f;
        public float outerStandRadius = 23.5f;
        public float innerStandY = 2.42f;
        public float outerStandY = 3.15f;

        private struct SpectatorInstance
        {
            public Vector3 basePos;
            public Quaternion baseRot;
            public Vector3 scale;
            public float bobSpeed;
            public float bobPhase;
            public int paletteIdx;
        }

        private Mesh _spectatorMesh;
        private readonly List<SpectatorInstance> _spectators = new List<SpectatorInstance>();
        private Matrix4x4[][] _batches;
        private int[] _batchCounts;

        private void Start()
        {
            _spectatorMesh = ArmorMeshLibrary.GetMesh(ArmorShape.SpectatorSilhouette);
            if (tunicMaterials == null || tunicMaterials.Length == 0 || _spectatorMesh == null) return;

            foreach (var mat in tunicMaterials)
            {
                if (mat != null) mat.enableInstancing = true;
            }

            GenerateCrowdLayout();

            int palCount = tunicMaterials.Length;
            _batches = new Matrix4x4[palCount][];
            _batchCounts = new int[palCount];

            for (int p = 0; p < palCount; p++)
            {
                int count = 0;
                for (int i = 0; i < _spectators.Count; i++)
                {
                    if (_spectators[i].paletteIdx == p) count++;
                }
                _batches[p] = new Matrix4x4[Mathf.Max(1, count)];
                _batchCounts[p] = count;
            }
        }

        private void GenerateCrowdLayout()
        {
            Random.State prev = Random.state;
            Random.InitState(77123);

            int palCount = tunicMaterials.Length;

            for (int bay = 0; bay < totalBays; bay++)
            {
                // Match Colosseum layout: even bays are shaded spectator grandstands, every 4th bay is a grand stone arch gateway
                if (bay % 4 == 0) continue;

                float bayStartAng = (bay / (float)totalBays) * Mathf.PI * 2f;
                float bayEndAng = ((bay + 1) / (float)totalBays) * Mathf.PI * 2f;

                // 2 Tiers of seated/standing crowd per grandstand bay
                for (int tier = 0; tier < 2; tier++)
                {
                    float rad = tier == 0 ? innerStandRadius : outerStandRadius;
                    float y = tier == 0 ? innerStandY : outerStandY;
                    int perRow = tier == 0 ? 5 : 6;

                    for (int s = 0; s < perRow; s++)
                    {
                        float t = (s + 0.5f) / perRow;
                        float ang = Mathf.Lerp(bayStartAng + 0.03f, bayEndAng - 0.03f, t) + Random.Range(-0.012f, 0.012f);
                        Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        Vector3 pos = dir * (rad + Random.Range(-0.18f, 0.18f)) + Vector3.up * y;
                        Quaternion lookCenter = Quaternion.LookRotation(-dir, Vector3.up) * Quaternion.Euler(0f, Random.Range(-14f, 14f), 0f);

                        _spectators.Add(new SpectatorInstance
                        {
                            basePos = pos,
                            baseRot = lookCenter,
                            scale = new Vector3(Random.Range(0.88f, 1.08f), Random.Range(0.90f, 1.12f), Random.Range(0.88f, 1.08f)),
                            bobSpeed = Random.Range(2.2f, 4.8f),
                            bobPhase = Random.Range(0f, Mathf.PI * 2f),
                            paletteIdx = Random.Range(0, palCount)
                        });
                    }
                }
            }

            Random.state = prev;
        }

        private void Update()
        {
            if (_spectatorMesh == null || _batches == null || tunicMaterials == null) return;

            int palCount = tunicMaterials.Length;
            int[] cursors = new int[palCount];
            float time = Time.time;

            for (int i = 0; i < _spectators.Count; i++)
            {
                SpectatorInstance sp = _spectators[i];
                float wave = Mathf.Sin(time * sp.bobSpeed + sp.bobPhase);
                float bobY = Mathf.Max(0f, wave) * 0.085f;
                Quaternion swayRot = sp.baseRot * Quaternion.Euler(0f, 0f, Mathf.Cos(time * sp.bobSpeed * 0.5f + sp.bobPhase) * 3.5f);

                int p = sp.paletteIdx;
                int slot = cursors[p]++;
                _batches[p][slot] = Matrix4x4.TRS(sp.basePos + new Vector3(0f, bobY, 0f), swayRot, sp.scale);
            }

            for (int p = 0; p < palCount; p++)
            {
                if (_batchCounts[p] > 0 && tunicMaterials[p] != null)
                {
                    Graphics.DrawMeshInstanced(_spectatorMesh, 0, tunicMaterials[p], _batches[p], _batchCounts[p]);
                }
            }
        }
    }
}
