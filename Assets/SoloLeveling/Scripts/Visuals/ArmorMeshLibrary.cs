using System.Collections.Generic;
using UnityEngine;

namespace SoloLeveling.Visuals
{
    public enum ArmorShape
    {
        CuirassBreastplate,
        LimbPlateSegment,
        PauldronDome,
        KnightSalletHelm,
        BeardedAxeBlade,
        FlangedMaceHead,
        CurvedWarHorn,
        RoundShieldDomed,
        HeraldicCapeCloth,
        FlatCircularDisc,
        PitchedGableRoof,
        GableWallTriangle,
        ConicalSpireRoof,
        PineBoughCone,
        JaggedBoulder,
        SabatonBoot,
        CurvedTassetPlate,
        SpectatorSilhouette
    }

    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter))]
    public class ProceduralArmorPart : MonoBehaviour
    {
        public ArmorShape shape;

        private void OnEnable()
        {
            ApplyMesh();
        }

        public void ApplyMesh()
        {
            var mr = GetComponent<MeshRenderer>();
            if (mr != null && mr.isPartOfStaticBatch) return;

            var mf = GetComponent<MeshFilter>();
            if (mf != null && (mf.sharedMesh == null || !Application.isPlaying))
            {
                mf.sharedMesh = ArmorMeshLibrary.GetMesh(shape);
            }
        }
    }

    /// <summary>
    /// Feeds real-time character movement velocity to the GPU HeraldicClothWindURP vertex shader
    /// via MaterialPropertyBlock (zero CPU mesh rebuilding!).
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class ClothWaveAnimator : MonoBehaviour
    {
        public float windSpeed = 3.2f;
        public float waveAmplitude = 0.055f;

        private Renderer _rend;
        private MaterialPropertyBlock _mpb;
        private Vector3 _lastPos;
        private float _smoothLean;
        private static readonly int MotionLeanId = Shader.PropertyToID("_MotionLean");

        private void Start()
        {
            _rend = GetComponent<Renderer>();
            _mpb = new MaterialPropertyBlock();
            _lastPos = transform.position;
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || _rend == null) return;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            float speed = ((transform.position - _lastPos) / dt).magnitude;
            _lastPos = transform.position;

            float targetLean = Mathf.Clamp01(speed / 6.5f);
            _smoothLean = Mathf.Lerp(_smoothLean, targetLean, 10f * dt);

            _rend.GetPropertyBlock(_mpb);
            _mpb.SetFloat(MotionLeanId, _smoothLean);
            _rend.SetPropertyBlock(_mpb);
        }
    }

    public static class ArmorMeshLibrary
    {
        private static readonly Dictionary<ArmorShape, Mesh> Cache = new Dictionary<ArmorShape, Mesh>();

        public static Mesh GetMesh(ArmorShape shape)
        {
            if (Cache.TryGetValue(shape, out Mesh existing) && existing != null)
            {
                return existing;
            }

            Mesh built = shape switch
            {
                ArmorShape.CuirassBreastplate => BuildCuirass(),
                ArmorShape.LimbPlateSegment => BuildLimbSegment(),
                ArmorShape.PauldronDome => BuildPauldron(),
                ArmorShape.KnightSalletHelm => BuildSalletHelm(),
                ArmorShape.BeardedAxeBlade => BuildBeardedAxeBlade(),
                ArmorShape.FlangedMaceHead => BuildFlangedMace(),
                ArmorShape.CurvedWarHorn => BuildCurvedHorn(),
                ArmorShape.RoundShieldDomed => BuildRoundShield(),
                ArmorShape.HeraldicCapeCloth => BuildSingleSidedSubdividedCloth(10, 14),
                ArmorShape.FlatCircularDisc => BuildFlatDisc(48),
                ArmorShape.PitchedGableRoof => BuildPitchedRoof(),
                ArmorShape.GableWallTriangle => BuildGableTriangle(),
                ArmorShape.ConicalSpireRoof => BuildConicalSpire(20),
                ArmorShape.PineBoughCone => BuildPineBough(16),
                ArmorShape.JaggedBoulder => BuildJaggedBoulder(),
                ArmorShape.SabatonBoot => BuildSabatonBoot(),
                ArmorShape.CurvedTassetPlate => BuildCurvedTasset(),
                ArmorShape.SpectatorSilhouette => BuildSpectatorMesh(),
                _ => BuildLimbSegment()
            };

            built.name = $"Proc_{shape}";
            Cache[shape] = built;
            return built;
        }

        private static Mesh BuildCuirass()
        {
            Vector2[] profile =
            {
                new Vector2(0.01f, -0.30f),
                new Vector2(0.245f, -0.28f), // Flared segmented fauld skirt
                new Vector2(0.215f, -0.20f),
                new Vector2(0.195f, -0.12f), // Narrowed anatomical waist
                new Vector2(0.220f,  0.02f),
                new Vector2(0.258f,  0.17f), // Domed pectoral peak
                new Vector2(0.235f,  0.27f),
                new Vector2(0.155f,  0.35f), // Rolled gorget collar
                new Vector2(0.01f,   0.36f)
            };
            return BuildLathe(profile, 24, new Vector3(1.08f, 1.0f, 0.78f));
        }

        private static Mesh BuildLimbSegment()
        {
            Vector2[] profile =
            {
                new Vector2(0.01f, -0.50f),
                new Vector2(0.084f, -0.49f),
                new Vector2(0.073f, -0.38f),
                new Vector2(0.098f, -0.06f),
                new Vector2(0.106f,  0.34f),
                new Vector2(0.116f,  0.47f),
                new Vector2(0.01f,   0.50f)
            };
            return BuildLathe(profile, 20, Vector3.one);
        }

        private static Mesh BuildSabatonBoot()
        {
            // Contoured medieval armored knight boot (+Z toe, smooth rounded lames, zero boxy cube corners!)
            Vector2[] profile =
            {
                new Vector2(0.01f,  0.00f),
                new Vector2(0.082f, 0.01f),
                new Vector2(0.088f, 0.05f),
                new Vector2(0.076f, 0.11f),
                new Vector2(0.072f, 0.16f),
                new Vector2(0.01f,  0.17f)
            };
            Mesh m = BuildLathe(profile, 18, new Vector3(0.95f, 1.0f, 1.55f));
            Vector3[] v = m.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                // Elongate & taper forward instep (+Z) into a sleek armored sabaton toe
                if (v[i].z > 0f)
                {
                    float forward = v[i].z / 0.135f;
                    v[i].z += forward * 0.075f * (1f - Mathf.Clamp01(v[i].y / 0.16f) * 0.6f);
                    v[i].y *= Mathf.Lerp(1.0f, 0.68f, Mathf.Clamp01(forward));
                }
            }
            m.vertices = v;
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildCurvedTasset()
        {
            // Curved armored thigh tasset plate with beveled lames
            int rows = 5, cols = 6;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int r = 0; r <= rows; r++)
            {
                float v = (float)r / rows;
                float y = Mathf.Lerp(0.11f, -0.13f, v);
                float lameRidge = (r % 2 == 1) ? 0.007f : 0f;
                for (int c = 0; c <= cols; c++)
                {
                    float u = (float)c / cols;
                    float ang = Mathf.Lerp(-0.75f, 0.75f, u);
                    float rad = 0.13f + lameRidge;
                    verts.Add(new Vector3(Mathf.Cos(ang) * 0.04f, y, Mathf.Sin(ang) * rad));
                    uvs.Add(new Vector2(u, v));
                }
            }

            Vector3[] vArr = verts.ToArray();
            int stride = cols + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int i0 = r * stride + c, i1 = i0 + 1, i2 = i0 + stride, i3 = i2 + 1;
                    AddTriFacing(tris, vArr, i0, i1, i2, Vector3.right);
                    AddTriFacing(tris, vArr, i1, i3, i2, Vector3.right);
                    AddTriFacing(tris, vArr, i0, i1, i2, Vector3.left);
                    AddTriFacing(tris, vArr, i1, i3, i2, Vector3.left);
                }
            }
            return FinalizeMesh(vArr, uvs.ToArray(), tris.ToArray());
        }

        private static Mesh BuildSpectatorMesh()
        {
            // Low-poly silhouetted medieval spectator (tunic torso + shoulders + hooded head) for GPU Instancing!
            Vector2[] profile =
            {
                new Vector2(0.01f,  0.00f),
                new Vector2(0.24f,  0.02f),
                new Vector2(0.22f,  0.55f),
                new Vector2(0.28f,  0.95f), // Broad tunic shoulders
                new Vector2(0.12f,  1.12f), // Neck
                new Vector2(0.15f,  1.28f), // Head / Hood
                new Vector2(0.11f,  1.42f),
                new Vector2(0.01f,  1.46f)
            };
            return BuildLathe(profile, 10, new Vector3(1.05f, 1.0f, 0.75f));
        }

        private static Mesh BuildPauldron()
        {
            int rings = 9;
            int segs = 16;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float phi = Mathf.Lerp(0.16f, 1.96f, v);
                float rad = 0.162f + Mathf.Sin(v * Mathf.PI) * 0.036f + (r % 2 == 1 ? 0.007f : 0f);
                float y = Mathf.Cos(phi) * 0.165f;
                float ringR = Mathf.Sin(phi) * rad;

                for (int s = 0; s <= segs; s++)
                {
                    float u = (float)s / segs;
                    float theta = Mathf.Lerp(-Mathf.PI * 0.64f, Mathf.PI * 0.64f, u);
                    verts.Add(new Vector3(Mathf.Cos(theta) * ringR, y, Mathf.Sin(theta) * ringR * 1.08f));
                    uvs.Add(new Vector2(u, v));
                }
            }

            Vector3[] vArr = verts.ToArray();
            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * stride + s, i1 = i0 + 1, i2 = i0 + stride, i3 = i2 + 1;
                    Vector3 outDir = (vArr[i0] + vArr[i3]).normalized;
                    if (outDir.sqrMagnitude < 0.001f) outDir = Vector3.right;
                    AddTriFacing(tris, vArr, i0, i1, i2, outDir);
                    AddTriFacing(tris, vArr, i1, i3, i2, outDir);
                    AddTriFacing(tris, vArr, i0, i1, i2, -outDir);
                    AddTriFacing(tris, vArr, i1, i3, i2, -outDir);
                }
            }
            return FinalizeMesh(vArr, uvs.ToArray(), tris.ToArray());
        }

        private static Mesh BuildSalletHelm()
        {
            Vector2[] profile =
            {
                new Vector2(0.01f, -0.14f),
                new Vector2(0.168f, -0.13f),
                new Vector2(0.152f, -0.04f),
                new Vector2(0.178f,  0.04f),
                new Vector2(0.162f,  0.12f),
                new Vector2(0.170f,  0.20f),
                new Vector2(0.128f,  0.29f),
                new Vector2(0.01f,   0.335f)
            };

            Mesh m = BuildLathe(profile, 22, new Vector3(0.95f, 1.0f, 1.08f));
            Vector3[] v = m.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                if (v[i].z > 0.05f && v[i].y > -0.05f && v[i].y < 0.11f)
                {
                    float centerPeak = 1f - Mathf.Clamp01(Mathf.Abs(v[i].x) / 0.16f);
                    v[i].z += centerPeak * 0.048f;
                }
                else if (v[i].z < -0.05f && v[i].y < 0.0f)
                {
                    v[i].z -= 0.038f;
                    v[i].y -= 0.02f;
                }
            }
            m.vertices = v;
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildBeardedAxeBlade()
        {
            Vector2[] poly =
            {
                new Vector2(0.00f,  0.10f),
                new Vector2(0.16f,  0.15f),
                new Vector2(0.35f,  0.23f),
                new Vector2(0.43f,  0.07f),
                new Vector2(0.45f, -0.10f),
                new Vector2(0.39f, -0.28f),
                new Vector2(0.26f, -0.37f),
                new Vector2(0.18f, -0.20f),
                new Vector2(0.10f, -0.09f),
                new Vector2(0.00f, -0.08f)
            };

            int n = poly.Length;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? 1f : -1f;
                for (int i = 0; i < n; i++)
                {
                    float sharpTaper = Mathf.Lerp(0.026f, 0.003f, Mathf.Clamp01((poly[i].x - 0.12f) / 0.28f));
                    verts.Add(new Vector3(sign * sharpTaper, poly[i].y, poly[i].x));
                    uvs.Add(new Vector2(poly[i].x * 2f, poly[i].y + 0.5f));
                }
            }

            Vector2 center2D = new Vector2(0.22f, -0.04f);
            int cPos = verts.Count;
            verts.Add(new Vector3(0.020f, center2D.y, center2D.x));
            uvs.Add(new Vector2(0.5f, 0.5f));

            int cNeg = verts.Count;
            verts.Add(new Vector3(-0.020f, center2D.y, center2D.x));
            uvs.Add(new Vector2(0.5f, 0.5f));

            Vector3[] vArr = verts.ToArray();
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                AddTriFacing(tris, vArr, cPos, i, next, Vector3.right);
                AddTriFacing(tris, vArr, cNeg, n + i, n + next, Vector3.left);

                Vector2 edgeDir = poly[next] - poly[i];
                Vector3 rimOut = new Vector3(0f, -edgeDir.x, edgeDir.y);
                if (Vector3.Dot(rimOut, new Vector3(0f, poly[i].y - center2D.y, poly[i].x - center2D.x)) < 0f)
                    rimOut = -rimOut;

                AddTriFacing(tris, vArr, i, next, n + i, rimOut);
                AddTriFacing(tris, vArr, next, n + next, n + i, rimOut);
            }
            return FinalizeMesh(vArr, uvs.ToArray(), tris.ToArray());
        }

        private static Mesh BuildFlangedMace()
        {
            Vector2[] profile =
            {
                new Vector2(0.01f, -0.18f),
                new Vector2(0.06f, -0.16f),
                new Vector2(0.15f, -0.08f),
                new Vector2(0.17f,  0.02f),
                new Vector2(0.14f,  0.12f),
                new Vector2(0.05f,  0.18f),
                new Vector2(0.01f,  0.22f)
            };
            Mesh m = BuildLathe(profile, 24, Vector3.one);
            Vector3[] v = m.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                float r = Mathf.Sqrt(v[i].x * v[i].x + v[i].z * v[i].z);
                if (r > 0.08f)
                {
                    float ang = Mathf.Atan2(v[i].z, v[i].x);
                    float flange = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 3f)), 3f) * 0.068f;
                    Vector2 dir = new Vector2(v[i].x, v[i].z).normalized;
                    v[i].x += dir.x * flange;
                    v[i].z += dir.y * flange;
                }
            }
            m.vertices = v;
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildCurvedHorn()
        {
            int rings = 11, segs = 12;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int r = 0; r <= rings; r++)
            {
                float t = (float)r / rings;
                Vector3 spine = new Vector3(Mathf.Sin(t * 1.18f) * 0.17f, t * 0.44f + t * t * 0.12f, t * t * 0.14f);
                float radius = Mathf.Lerp(0.064f, 0.005f, t);

                for (int s = 0; s <= segs; s++)
                {
                    float ang = ((float)s / segs) * Mathf.PI * 2f;
                    verts.Add(spine + new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius));
                    uvs.Add(new Vector2((float)s / segs, t));
                }
            }

            Vector3[] vArr = verts.ToArray();
            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * stride + s, i1 = i0 + 1, i2 = i0 + stride, i3 = i2 + 1;
                    float t = (float)r / rings;
                    Vector3 spine = new Vector3(Mathf.Sin(t * 1.18f) * 0.17f, t * 0.44f + t * t * 0.12f, t * t * 0.14f);
                    Vector3 outDir = (vArr[i0] - spine).normalized;
                    AddTriFacing(tris, vArr, i0, i1, i2, outDir);
                    AddTriFacing(tris, vArr, i1, i3, i2, outDir);
                }
            }
            return FinalizeMesh(vArr, uvs.ToArray(), tris.ToArray());
        }

        private static Mesh BuildRoundShield()
        {
            Vector2[] profile =
            {
                new Vector2(0.005f, 0.11f),
                new Vector2(0.09f,  0.09f),
                new Vector2(0.12f,  0.055f),
                new Vector2(0.38f,  0.035f),
                new Vector2(0.42f,  0.044f),
                new Vector2(0.42f, -0.015f),
                new Vector2(0.01f, -0.010f)
            };
            Mesh m = BuildLathe(profile, 24, Vector3.one);
            Vector3[] v = m.vertices;
            Vector2[] uvs = new Vector2[v.Length];
            Quaternion rot = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = rot * v[i];
                uvs[i] = new Vector2(v[i].x / 0.84f + 0.5f, v[i].y / 0.84f + 0.5f);
            }
            m.vertices = v;
            m.uv = uvs;
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildSingleSidedSubdividedCloth(int cols, int rows)
        {
            // HeraldicClothWindURP renders Cull Off with VFACE normal flip, so single smooth sheet avoids Z-fighting on alpha fringe!
            int vertCount = (cols + 1) * (rows + 1);
            Vector3[] verts = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            var tris = new List<int>();

            for (int r = 0; r <= rows; r++)
            {
                float v = (float)r / rows;
                float halfWidth = Mathf.Lerp(0.22f, 0.35f, v);
                float y = -v * 1.05f;
                for (int c = 0; c <= cols; c++)
                {
                    float u = (float)c / cols;
                    float x = Mathf.Lerp(-halfWidth, halfWidth, u);
                    float pleatZ = Mathf.Sin(u * Mathf.PI * 3f) * 0.020f * v - v * 0.06f;
                    int idx = r * (cols + 1) + c;
                    verts[idx] = new Vector3(x, y, pleatZ);
                    uvs[idx] = new Vector2(u, 1f - v);
                }
            }

            int stride = cols + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int i0 = r * stride + c, i1 = i0 + 1, i2 = i0 + stride, i3 = i2 + 1;
                    AddTriFacing(tris, verts, i0, i1, i2, Vector3.back);
                    AddTriFacing(tris, verts, i1, i3, i2, Vector3.back);
                }
            }
            return FinalizeMesh(verts, uvs, tris.ToArray());
        }

        private static Mesh BuildPitchedRoof()
        {
            const float halfW = 0.56f, peakY = 0.52f, halfL = 0.54f, thick = 0.055f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uva, Vector2 uvb, Vector2 uvc, Vector2 uvd, Vector3 outDir)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(uva); uvs.Add(uvb); uvs.Add(uvc); uvs.Add(uvd);
                Vector3[] arr = verts.ToArray();
                AddTriFacing(tris, arr, i, i + 1, i + 2, outDir);
                AddTriFacing(tris, arr, i, i + 2, i + 3, outDir);
            }

            Vector3 rTF = new Vector3(0f, peakY, halfL), rTB = new Vector3(0f, peakY, -halfL);
            Vector3 eLF = new Vector3(-halfW, 0f, halfL), eLB = new Vector3(-halfW, 0f, -halfL);
            Vector3 eRF = new Vector3(halfW, 0f, halfL), eRB = new Vector3(halfW, 0f, -halfL);
            Vector3 rBF = new Vector3(0f, peakY - thick, halfL), rBB = new Vector3(0f, peakY - thick, -halfL);
            Vector3 bLF = new Vector3(-halfW, -thick, halfL), bLB = new Vector3(-halfW, -thick, -halfL);
            Vector3 bRF = new Vector3(halfW, -thick, halfL), bRB = new Vector3(halfW, -thick, -halfL);

            AddQuad(eLB, eLF, rTF, rTB, new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 1.5f), new Vector2(0, 1.5f), new Vector3(-0.7f, 0.7f, 0f));
            AddQuad(eRF, eRB, rTB, rTF, new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 1.5f), new Vector2(0, 1.5f), new Vector3(0.7f, 0.7f, 0f));
            AddQuad(bLF, bLB, rBB, rBF, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, new Vector3(0.5f, -0.8f, 0f));
            AddQuad(bRB, bRF, rBF, rBB, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, new Vector3(-0.5f, -0.8f, 0f));
            return FinalizeMesh(verts.ToArray(), uvs.ToArray(), tris.ToArray());
        }

        private static Mesh BuildGableTriangle()
        {
            Vector3[] verts =
            {
                new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0f, 0.50f, 0.5f),
                new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0f, 0.50f, -0.5f)
            };
            Vector2[] uvs = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0.8f), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0.5f, 0.8f) };
            var tris = new List<int>();
            AddTriFacing(tris, verts, 0, 1, 2, Vector3.forward);
            AddTriFacing(tris, verts, 3, 4, 5, Vector3.back);
            return FinalizeMesh(verts, uvs, tris.ToArray());
        }

        private static Mesh BuildConicalSpire(int segments)
        {
            Vector2[] profile =
            {
                new Vector2(0.01f, 0.00f), new Vector2(0.52f, 0.00f), new Vector2(0.50f, 0.04f),
                new Vector2(0.32f, 0.36f), new Vector2(0.15f, 0.68f), new Vector2(0.008f, 1.00f)
            };
            return BuildLathe(profile, segments, Vector3.one);
        }

        private static Mesh BuildPineBough(int segments)
        {
            int rings = 5;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float baseRad = Mathf.Lerp(0.52f, 0.02f, Mathf.Pow(v, 0.85f));
                float baseY = v * 0.95f;
                for (int s = 0; s <= segments; s++)
                {
                    float u = (float)s / segments;
                    float ang = u * Mathf.PI * 2f;
                    float boughWave = (1f - v) * Mathf.Cos(ang * 7f);
                    float rad = baseRad * (1f + boughWave * 0.18f);
                    verts.Add(new Vector3(Mathf.Sin(ang) * rad, baseY - Mathf.Max(0f, boughWave) * 0.09f, Mathf.Cos(ang) * rad));
                    uvs.Add(new Vector2(u * 2f, v * 2f));
                }
            }
            Vector3[] vArr = verts.ToArray();
            int stride = segments + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int i0 = r * stride + s, i1 = i0 + 1, i2 = i0 + stride, i3 = i2 + 1;
                    Vector3 outDir = new Vector3(vArr[i0].x, 0.35f, vArr[i0].z).normalized;
                    AddTriFacing(tris, vArr, i0, i1, i2, outDir);
                    AddTriFacing(tris, vArr, i1, i3, i2, outDir);
                }
            }
            return FinalizeMesh(vArr, uvs.ToArray(), tris.ToArray());
        }

        private static Mesh BuildJaggedBoulder()
        {
            int lat = 7, lon = 10;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int y = 0; y <= lat; y++)
            {
                float v = (float)y / lat;
                float phi = Mathf.Lerp(Mathf.PI * 0.88f, 0.05f, v);
                for (int x = 0; x <= lon; x++)
                {
                    float u = (float)x / lon;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Sin(phi) * Mathf.Sin(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Cos(theta));
                    float n = Mathf.PerlinNoise(dir.x * 2.1f + 5.3f, dir.z * 2.1f + dir.y * 1.7f + 8.1f);
                    Vector3 p = dir * (0.46f + (n - 0.5f) * 0.24f);
                    if (p.y < -0.15f) p.y *= 0.45f;
                    verts.Add(p);
                    uvs.Add(new Vector2(u * 2f, v * 2f));
                }
            }
            Vector3[] vArr = verts.ToArray();
            int stride = lon + 1;
            for (int y = 0; y < lat; y++)
            {
                for (int x = 0; x < lon; x++)
                {
                    int i0 = y * stride + x, i1 = i0 + 1, i2 = i0 + stride, i3 = i2 + 1;
                    AddTriFacing(tris, vArr, i0, i1, i2, (vArr[i0] + vArr[i3]) * 0.5f);
                    AddTriFacing(tris, vArr, i1, i3, i2, (vArr[i0] + vArr[i3]) * 0.5f);
                }
            }
            return FinalizeMesh(vArr, uvs.ToArray(), tris.ToArray());
        }

        private static Mesh BuildFlatDisc(int segments)
        {
            int halfCount = segments + 2;
            Vector3[] verts = new Vector3[halfCount * 2];
            Vector2[] uvs = new Vector2[halfCount * 2];
            var tris = new List<int>();

            verts[0] = Vector3.zero; uvs[0] = new Vector2(0.5f, 0.5f);
            verts[halfCount] = Vector3.zero; uvs[halfCount] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i <= segments; i++)
            {
                float ang = ((float)i / segments) * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang) * 0.5f, cz = Mathf.Sin(ang) * 0.5f;
                verts[1 + i] = new Vector3(cx, 0f, cz); uvs[1 + i] = new Vector2(cx + 0.5f, cz + 0.5f);
                verts[halfCount + 1 + i] = new Vector3(cx, 0f, cz); uvs[halfCount + 1 + i] = new Vector2(cx + 0.5f, cz + 0.5f);
            }

            for (int i = 0; i < segments; i++)
            {
                AddTriFacing(tris, verts, 0, 1 + i, 2 + i, Vector3.up);
                AddTriFacing(tris, verts, halfCount, halfCount + 1 + i, halfCount + 2 + i, Vector3.down);
            }
            return FinalizeMesh(verts, uvs, tris.ToArray());
        }

        private static Mesh BuildLathe(Vector2[] profile, int segments, Vector3 scale)
        {
            int rings = profile.Length;
            int vertCount = rings * (segments + 1);
            Vector3[] verts = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            var tris = new List<int>();

            float minY = profile[0].y;
            float spanY = Mathf.Max(0.001f, profile[rings - 1].y - minY);

            for (int r = 0; r < rings; r++)
            {
                float rad = profile[r].x, y = profile[r].y, v = (y - minY) / spanY;
                for (int s = 0; s <= segments; s++)
                {
                    float u = (float)s / segments;
                    float ang = u * Mathf.PI * 2f;
                    int idx = r * (segments + 1) + s;
                    verts[idx] = new Vector3(Mathf.Sin(ang) * rad * scale.x, y * scale.y, Mathf.Cos(ang) * rad * scale.z);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int stride = segments + 1;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int i0 = r * stride + s, i1 = i0 + 1, i2 = i0 + stride, i3 = i2 + 1;
                    Vector3 mid = (verts[i0] + verts[i1] + verts[i2] + verts[i3]) * 0.25f;
                    Vector3 outDir = new Vector3(mid.x, 0f, mid.z);
                    if (outDir.sqrMagnitude < 0.00001f) outDir = r == 0 ? Vector3.down : Vector3.up;
                    AddTriFacing(tris, verts, i0, i1, i2, outDir);
                    AddTriFacing(tris, verts, i1, i3, i2, outDir);
                }
            }
            return FinalizeMesh(verts, uvs, tris.ToArray());
        }

        private static void AddTriFacing(List<int> tris, Vector3[] verts, int a, int b, int c, Vector3 outward)
        {
            Vector3 cross = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
            if (cross.sqrMagnitude < 1e-10f) return;
            if (Vector3.Dot(cross, outward) >= 0f) { tris.Add(a); tris.Add(b); tris.Add(c); }
            else { tris.Add(a); tris.Add(c); tris.Add(b); }
        }

        private static Mesh FinalizeMesh(Vector3[] verts, Vector2[] uvs, int[] tris)
        {
            var mesh = new Mesh();
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
