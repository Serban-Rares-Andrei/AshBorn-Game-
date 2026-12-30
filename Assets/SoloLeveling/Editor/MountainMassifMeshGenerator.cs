using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoloLeveling.Editor
{
    /// <summary>
    /// Procedural sculpted mountain massif & floating-island bedrock generator.
    /// Produces 4 distinct high-detail rock massif silhouettes (with ridged multifractal crests,
    /// tilted geological terracing, vertical erosion gullies, flared talus skirts, and baked
    /// Vertex Color AO / Curvature for MountainRockURP) plus the stratified Arena Underbelly.
    /// </summary>
    public static class MountainMassifMeshGenerator
    {
        public enum MassifVariant
        {
            AsymmetricRidge = 0,
            TerracedCliff = 1,
            TwinPeaks = 2,
            ScreeShoulder = 3,
        }

        public static Mesh GenerateMountainMassif(MassifVariant variant, int seed, string meshName)
        {
            const int radialSegs = 44;
            const int heightRings = 28;

            // Total vertical span: base skirt at y = -1.15m (sinks cleanly into sloped terrain)
            // up to summit ~4.8m..6.2m depending on variant, with broad grounded footprint (R ~ 2.4m..3.0m).
            int cols = radialSegs + 1;
            int rows = heightRings + 1;
            var gridPos = new Vector3[rows * cols];
            var gridUvs = new Vector2[rows * cols];
            var gridGully = new float[rows * cols];

            float phaseA = (seed * 0.731f) % 6.283f;
            float phaseB = (seed * 1.317f) % 6.283f;

            // Variant shape parameters
            float baseRadius = 2.60f;
            float peakHeight = 5.40f;
            float ridgeAngle = phaseA;
            Vector2 summitOffset = Vector2.zero;

            switch (variant)
            {
                case MassifVariant.AsymmetricRidge:
                    baseRadius = 2.55f;
                    peakHeight = 5.85f;
                    summitOffset = new Vector2(Mathf.Cos(ridgeAngle) * 0.55f, Mathf.Sin(ridgeAngle) * 0.45f);
                    break;
                case MassifVariant.TerracedCliff:
                    baseRadius = 2.75f;
                    peakHeight = 4.95f;
                    summitOffset = new Vector2(Mathf.Cos(ridgeAngle + 0.8f) * 0.32f, Mathf.Sin(ridgeAngle + 0.8f) * 0.32f);
                    break;
                case MassifVariant.TwinPeaks:
                    baseRadius = 2.85f;
                    peakHeight = 5.65f;
                    summitOffset = new Vector2(Mathf.Cos(ridgeAngle) * 0.25f, Mathf.Sin(ridgeAngle) * 0.25f);
                    break;
                case MassifVariant.ScreeShoulder:
                    baseRadius = 2.95f;
                    peakHeight = 4.65f;
                    summitOffset = new Vector2(Mathf.Cos(ridgeAngle - 0.5f) * 0.42f, Mathf.Sin(ridgeAngle - 0.5f) * 0.42f);
                    break;
            }

            for (int ir = 0; ir <= heightRings; ir++)
            {
                float tRaw = ir / (float)heightRings; // 0 = deep buried root skirt (-2.6m), 1 = summit apex
                // Ring 0 is a steep buried root anchor at y = -2.6m so massifs never show floating bottoms on steep slopes!
                float tY = ir == 0 ? 0.0f : (ir - 1) / (float)(heightRings - 1);

                // Smooth non-linear profile: flared talus base -> steep cliff waist -> sharp ridge taper
                float baseProfileR = EvalRadialProfile(variant, tY);

                for (int ia = 0; ia <= radialSegs; ia++)
                {
                    int iaWrap = ia % radialSegs;
                    float ang = (iaWrap / (float)radialSegs) * Mathf.PI * 2f;
                    float dirX = Mathf.Cos(ang);
                    float dirZ = Mathf.Sin(ang);

                    // 1. Asymmetric crest elongation & rib spurs
                    float ridgeAlign = Mathf.Cos(ang - ridgeAngle);
                    float rib2 = Mathf.Abs(Mathf.Cos(ang * 2f + phaseA));
                    float rib3 = Mathf.Abs(Mathf.Sin(ang * 3f - phaseB));

                    float silhouetteScale = 1.0f;
                    if (variant == MassifVariant.AsymmetricRidge)
                    {
                        silhouetteScale = 1.0f + 0.28f * Mathf.Pow(Mathf.Abs(ridgeAlign), 1.4f) - 0.14f * (1f - rib3);
                    }
                    else if (variant == MassifVariant.TerracedCliff)
                    {
                        silhouetteScale = 1.0f + 0.20f * rib2 + 0.14f * Mathf.Sin(ang * 5f + phaseA);
                    }
                    else if (variant == MassifVariant.TwinPeaks)
                    {
                        // Elongate along ridge axis so twin summits sit naturally on a broad massif base
                        silhouetteScale = 1.0f + 0.36f * Mathf.Pow(Mathf.Abs(ridgeAlign), 1.5f);
                    }
                    else // ScreeShoulder
                    {
                        silhouetteScale = 1.0f + 0.24f * Mathf.Pow(rib3, 1.3f) + 0.12f * ridgeAlign;
                    }

                    // 2. Vertical erosion gullies / couloirs carved into upper and mid flanks
                    float gullyFreq = variant == MassifVariant.ScreeShoulder ? 5f : 6f;
                    float gullyRaw = Mathf.Abs(Mathf.Sin(ang * gullyFreq + phaseB + tY * 1.15f * Mathf.Sin(ang * 2f + phaseA)));
                    float gullyMask = Mathf.Pow(1.0f - gullyRaw, 2.2f) * Smoothstep(0.06f, 0.32f, tY) * (1.0f - Smoothstep(0.84f, 1.0f, tY));
                    float gullyDepth = (variant == MassifVariant.TerracedCliff ? 0.16f : 0.24f) * gullyMask;

                    // 3. Geological terracing / stepped cliff benches (organic warped fault shelves)
                    float terraceSteps = variant == MassifVariant.TerracedCliff ? 3.2f : 2.6f;
                    float tiltBias = (dirX * 0.34f + dirZ * 0.22f) * (1f - tY * 0.35f) + 0.18f * Mathf.Sin(ang * 2f + phaseA);
                    float strataPhase = (tY * terraceSteps + tiltBias) * Mathf.PI * 2f;
                    float terraceStep = Mathf.Sin(strataPhase) * 0.5f + 0.5f;
                    float terraceFactor = variant == MassifVariant.TerracedCliff ? 0.11f : 0.055f;
                    float terracePush = (terraceStep - 0.5f) * terraceFactor * Smoothstep(0.08f, 0.25f, tY) * (1f - Smoothstep(0.85f, 1.0f, tY));

                    // 4. 3D Ridged Multifractal rocky crags
                    Vector3 samplePt = new Vector3(dirX * (1.1f + (1f - tY) * 1.6f), tY * 2.8f, dirZ * (1.1f + (1f - tY) * 1.6f));
                    float ridged = RidgedNoise3D(samplePt * 1.35f + new Vector3(seed * 0.37f, 0f, seed * 0.51f), 3);
                    float detailFbm = Fbm3D(samplePt * 2.8f + new Vector3(4.1f, seed * 0.23f, 7.7f), 2);
                    float cragDisp = ((ridged - 0.42f) * 0.46f + (detailFbm - 0.5f) * 0.16f) * (1f - Smoothstep(0.90f, 1.0f, tY));

                    // 5. Flared scree/talus skirt at base (tY < 0.20)
                    float talusFlare = Smoothstep(0.24f, 0.0f, tY) * (0.28f + 0.14f * detailFbm);

                    float radius = baseRadius * (baseProfileR * silhouetteScale + cragDisp * baseProfileR - gullyDepth * baseProfileR + terracePush + talusFlare);
                    radius = Mathf.Max(0.02f, radius);

                    // Lean toward summitOffset as height rises
                    float leanT = Smoothstep(0.05f, 0.95f, tY);
                    float px = dirX * radius + summitOffset.x * leanT;
                    float pz = dirZ * radius + summitOffset.y * leanT;

                    // Vertical height sculpting (TwinPeaks carves a central saddle near apex; AsymmetricRidge forms sloped crest!)
                    float py = Mathf.Lerp(-1.15f, peakHeight, tY);
                    if (variant == MassifVariant.TwinPeaks)
                    {
                        float twinMod = Mathf.Abs(ridgeAlign);
                        float peakBumps = Smoothstep(0.60f, 1.0f, tY) * (0.65f * twinMod - 0.42f * (1f - twinMod));
                        // Make one twin slightly taller than the other
                        float asymBias = ridgeAlign > 0f ? 0.22f : -0.18f;
                        py += peakBumps + Smoothstep(0.68f, 1.0f, tY) * asymBias;
                    }
                    else if (variant == MassifVariant.AsymmetricRidge)
                    {
                        py += Smoothstep(0.50f, 1.0f, tY) * (0.36f * ridgeAlign + 0.18f * (ridged - 0.5f));
                    }
                    else if (variant == MassifVariant.TerracedCliff)
                    {
                        // Crisp stair-stepped plateau shelves
                        float stair = Mathf.Floor(tY * 5f) / 5f + Smoothstep(0.35f, 0.95f, (tY * 5f) % 1f) / 5f;
                        py = Mathf.Lerp(py, Mathf.Lerp(-1.15f, peakHeight, stair), 0.35f * Smoothstep(0.15f, 0.85f, tY));
                    }
                    else
                    {
                        py += Smoothstep(0.35f, 0.95f, tY) * (0.28f * (ridged - 0.45f) - 0.35f * gullyMask);
                    }

                    // Keep ring 0 deeply rooted at y = -3.10m (tucked inward) so downhill slopes never expose an open bottom!
                    if (ir == 0)
                    {
                        py = -3.10f;
                        px *= 0.84f;
                        pz *= 0.84f;
                    }
                    else if (ir == 1)
                    {
                        py = -1.35f;
                    }

                    int idx = ir * cols + ia;
                    gridPos[idx] = new Vector3(px, py, pz);
                    gridUvs[idx] = new Vector2(ia / (float)radialSegs * 4f, tY * 3f);
                    gridGully[idx] = gullyMask;
                }
            }

            // Build triangle list
            var tris = new List<int>(heightRings * radialSegs * 6);
            for (int ir = 0; ir < heightRings; ir++)
            {
                for (int ia = 0; ia < radialSegs; ia++)
                {
                    int a = ir * cols + ia;
                    int b = a + 1;
                    int c = (ir + 1) * cols + ia;
                    int d = c + 1;

                    // Outward normals in Unity left-handed space (ang increases CCW in XZ when viewed from +Y)
                    tris.Add(a); tris.Add(c); tris.Add(d);
                    tris.Add(a); tris.Add(d); tris.Add(b);
                }
            }

            // Compute smooth normals from actual triangle winding across wrapped radial seam
            var gridNormals = ComputeWrappedTriangleNormals(gridPos, tris, rows, cols, radialSegs);

            // Compute Vertex Colors: R = AO, G = Curvature (0 = gully/crevice, 0.5 = flat, 1 = sharp ridge), B = Base Talus, A = Summit Snow Bias
            var colors = new Color[rows * cols];
            for (int ir = 0; ir <= heightRings; ir++)
            {
                float tY = ir / (float)heightRings;
                int irD = Mathf.Max(0, ir - 1);
                int irU = Mathf.Min(heightRings, ir + 1);

                for (int ia = 0; ia <= radialSegs; ia++)
                {
                    int iaWrap = ia % radialSegs;
                    int iaL = (iaWrap - 1 + radialSegs) % radialSegs;
                    int iaR = (iaWrap + 1) % radialSegs;

                    int idx = ir * cols + ia;
                    Vector3 p = gridPos[idx];
                    Vector3 n = gridNormals[idx];

                    Vector3 pL = gridPos[ir * cols + iaL];
                    Vector3 pR = gridPos[ir * cols + iaR];
                    Vector3 pD = gridPos[irD * cols + iaWrap];
                    Vector3 pU = gridPos[irU * cols + iaWrap];

                    Vector3 avgNeighbor = (pL + pR + pD + pU) * 0.25f;
                    float avgLen = Mathf.Max(0.05f, (Vector3.Distance(p, pL) + Vector3.Distance(p, pR) + Vector3.Distance(p, pD) + Vector3.Distance(p, pU)) * 0.25f);
                    float signedCurv = -Vector3.Dot(avgNeighbor - p, n) / avgLen;
                    float curv01 = Mathf.Clamp01(0.50f + signedCurv * 1.45f);

                    float gully = gridGully[idx];
                    float ao = Mathf.Clamp01(0.84f - gully * 0.52f - Smoothstep(0.28f, 0.0f, tY) * 0.28f + (curv01 - 0.5f) * 0.34f);
                    ao = Mathf.Clamp(ao, 0.24f, 1.0f);

                    float talus = Smoothstep(0.32f, 0.02f, tY);
                    float snowBias = Smoothstep(0.42f, 0.90f, tY) * Mathf.Clamp01(n.y * 0.7f + 0.3f) * 0.45f;

                    colors[idx] = new Color(ao, curv01, talus, snowBias);
                }
            }

            var mesh = new Mesh
            {
                name = meshName,
                indexFormat = (rows * cols) > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(gridPos);
            mesh.SetNormals(gridNormals);
            mesh.SetUVs(0, gridUvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Sculpted stratified rock underbelly for Zone2_CircularArenaIsland (R = 61.2m down to -32.0m).
        /// Replaces the smooth inverted cone with stepped geological strata shelves, deep vertical fault
        /// cracks, craggy bedrock ribs, and baked Vertex Color AO / Curvature.
        /// </summary>
        public static Mesh GenerateSculptedArenaUnderbellyMesh()
        {
            const int angularSegs = 80;
            const int depthRings = 30;
            const float topRadius = 62.0f;
            const float maxDepth = 32.5f;

            int cols = angularSegs + 1;
            int rows = depthRings + 1;
            var gridPos = new Vector3[rows * cols];
            var gridUvs = new Vector2[rows * cols];
            var gridCrevice = new float[rows * cols];

            for (int ir = 0; ir <= depthRings; ir++)
            {
                float tD = ir / (float)depthRings; // 0 = top rim (y = -1.85m flush with Arena_ModularTopDeck!), 1 = bottom craggy apex

                // Inverted rocky profile: steep cliff overhang below rim -> stepped narrowing shelves -> sharp bedrock keel
                float baseR = topRadius * Mathf.Pow(1.0f - tD, 0.78f);
                if (tD > 0.88f)
                {
                    float tipT = (tD - 0.88f) / 0.12f;
                    baseR *= (1.0f - tipT * 0.92f);
                }

                // Geological strata ledges starting flush at -1.80m (under Arena_ModularTopDeck outerTuck = -1.85m)
                float baseY = Mathf.Lerp(-1.80f, -maxDepth, Mathf.Pow(tD, 1.04f));

                for (int ia = 0; ia <= angularSegs; ia++)
                {
                    int iaWrap = ia % angularSegs;
                    float ang = (iaWrap / (float)angularSegs) * Mathf.PI * 2f;
                    float dirX = Mathf.Cos(ang);
                    float dirZ = Mathf.Sin(ang);

                    // 7 major fractured rock buttress ribs + secondary vertical fault crevices
                    float rib7 = Mathf.Cos(ang * 7f + 0.6f + tD * 0.85f);
                    float faultWave = Mathf.Abs(Mathf.Sin(ang * 6f - 0.9f + tD * 0.4f));
                    float faultCrack = Mathf.Pow(1.0f - faultWave, 2.8f) * Smoothstep(0.05f, 0.25f, tD) * (1.0f - Smoothstep(0.86f, 1.0f, tD));

                    // Tilted horizontal strata benches (stepped overhanging rock shelves)
                    float strataTilt = (dirX * 0.18f + dirZ * 0.12f) * (1f - tD * 0.5f);
                    float strataPhase = (tD * 6.5f + strataTilt) * Mathf.PI * 2f;
                    float strataStep = Mathf.SmoothStep(0.15f, 0.85f, Mathf.Sin(strataPhase) * 0.5f + 0.5f);
                    float strataOut = (strataStep - 0.5f) * 3.8f * Smoothstep(0.04f, 0.16f, tD) * (1f - Smoothstep(0.85f, 1.0f, tD));

                    // 3D ridged rock fracturing
                    Vector3 samplePt = new Vector3(dirX * (1.4f + (1f - tD) * 1.8f), tD * 3.2f, dirZ * (1.4f + (1f - tD) * 1.8f));
                    float ridged = RidgedNoise3D(samplePt * 1.45f + new Vector3(2.3f, 5.1f, 8.7f), 3);
                    float fbm = Fbm3D(samplePt * 2.5f + new Vector3(9.2f, 1.4f, 3.6f), 2);

                    float radialEnv = Smoothstep(0.0f, 0.08f, tD) * (1f - Smoothstep(0.92f, 1.0f, tD));
                    float radOffset = (rib7 * 3.1f + (ridged - 0.45f) * 5.2f + (fbm - 0.5f) * 2.2f - faultCrack * 4.8f) * radialEnv + strataOut;
                    float r = Mathf.Max(ir == depthRings ? 0.0f : 0.35f, baseR + radOffset);

                    float yOffset = ((ridged - 0.5f) * 2.1f + strataTilt * 2.8f + (strataStep - 0.5f) * 0.9f) * radialEnv;
                    if (ir == 0) yOffset = 0f;

                    int idx = ir * cols + ia;
                    gridPos[idx] = new Vector3(dirX * r, baseY + yOffset, dirZ * r);
                    gridUvs[idx] = new Vector2((ia / (float)angularSegs) * 14f, (baseY + yOffset) * 0.15f);
                    gridCrevice[idx] = faultCrack;
                }
            }

            var tris = new List<int>(depthRings * angularSegs * 6);
            for (int ir = 0; ir < depthRings; ir++)
            {
                for (int ia = 0; ia < angularSegs; ia++)
                {
                    int a = ir * cols + ia;
                    int b = a + 1;
                    int c = (ir + 1) * cols + ia;
                    int d = c + 1;

                    // Outward/downward winding for the inverted floating island hull (visible from outside & below)
                    tris.Add(a); tris.Add(d); tris.Add(c);
                    tris.Add(a); tris.Add(b); tris.Add(d);
                }
            }

            var gridNormals = ComputeWrappedTriangleNormals(gridPos, tris, rows, cols, angularSegs);

            var colors = new Color[rows * cols];
            for (int ir = 0; ir <= depthRings; ir++)
            {
                float tD = ir / (float)depthRings;
                int irD = Mathf.Max(0, ir - 1);
                int irU = Mathf.Min(depthRings, ir + 1);

                for (int ia = 0; ia <= angularSegs; ia++)
                {
                    int iaWrap = ia % angularSegs;
                    int iaL = (iaWrap - 1 + angularSegs) % angularSegs;
                    int iaR = (iaWrap + 1) % angularSegs;

                    int idx = ir * cols + ia;
                    Vector3 p = gridPos[idx];
                    Vector3 n = gridNormals[idx];

                    Vector3 pL = gridPos[ir * cols + iaL];
                    Vector3 pR = gridPos[ir * cols + iaR];
                    Vector3 pD = gridPos[irD * cols + iaWrap];
                    Vector3 pU = gridPos[irU * cols + iaWrap];

                    Vector3 avgN = (pL + pR + pD + pU) * 0.25f;
                    float avgLen = Mathf.Max(0.1f, (Vector3.Distance(p, pL) + Vector3.Distance(p, pR) + Vector3.Distance(p, pD) + Vector3.Distance(p, pU)) * 0.25f);
                    float signedCurv = -Vector3.Dot(avgN - p, n) / avgLen;
                    float curv01 = Mathf.Clamp01(0.50f + signedCurv * 1.40f);

                    float crevice = gridCrevice[idx];
                    // Deeper undersides & fault cracks get stronger AO
                    float ao = Mathf.Clamp01(0.86f - tD * 0.34f - crevice * 0.48f + (curv01 - 0.5f) * 0.30f);
                    ao = Mathf.Clamp(ao, 0.22f, 1.0f);

                    float topRimSnow = Smoothstep(0.10f, 0.0f, tD) * 0.35f;
                    colors[idx] = new Color(ao, curv01, 0f, topRimSnow);
                }
            }

            var mesh = new Mesh
            {
                name = "Zone2_ModularCircularArenaUnderbellyMesh",
                indexFormat = (rows * cols) > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(gridPos);
            mesh.SetNormals(gridNormals);
            mesh.SetUVs(0, gridUvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // =========================================================================================
        // PROFILE, NORMAL & 3D RIDGED MULTIFRACTAL NOISE HELPERS
        // =========================================================================================
        private static float EvalRadialProfile(MassifVariant variant, float tY)
        {
            switch (variant)
            {
                case MassifVariant.AsymmetricRidge:
                    return Mathf.Pow(1.0f - tY * 0.96f, 0.72f);
                case MassifVariant.TerracedCliff:
                    // Broad cliff shoulders holding width higher up before tapering at crest
                    return Mathf.Pow(1.0f - tY * 0.92f, 0.56f) * (1.0f - Smoothstep(0.76f, 1.0f, tY) * 0.78f);
                case MassifVariant.TwinPeaks:
                    return Mathf.Pow(1.0f - tY * 0.93f, 0.66f);
                default: // ScreeShoulder
                    return Mathf.Pow(1.0f - tY * 0.95f, 0.78f);
            }
        }

        private static Vector3[] ComputeWrappedTriangleNormals(Vector3[] pos, List<int> tris, int rows, int cols, int wrapSegs)
        {
            var normals = new Vector3[rows * cols];
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int i0 = tris[t];
                int i1 = tris[t + 1];
                int i2 = tris[t + 2];
                Vector3 fn = Vector3.Cross(pos[i1] - pos[i0], pos[i2] - pos[i0]);
                normals[i0] += fn;
                normals[i1] += fn;
                normals[i2] += fn;
            }

            // Weld seam normals between ia=0 and ia=wrapSegs on every ring
            for (int ir = 0; ir < rows; ir++)
            {
                int iFirst = ir * cols;
                int iLast = ir * cols + wrapSegs;
                Vector3 combined = normals[iFirst] + normals[iLast];
                normals[iFirst] = combined;
                normals[iLast] = combined;
            }

            for (int i = 0; i < normals.Length; i++)
            {
                normals[i] = normals[i].sqrMagnitude > 1e-8f ? normals[i].normalized : Vector3.up;
            }
            return normals;
        }

        private static float RidgedNoise3D(Vector3 p, int octaves)
        {
            float sum = 0f;
            float amp = 0.52f;
            float norm = 0f;
            Vector3 q = p;
            for (int i = 0; i < octaves; i++)
            {
                float n = ValueNoise3D(q);
                float r = 1.0f - Mathf.Abs(n * 2.0f - 1.0f);
                sum += amp * (r * r);
                norm += amp;
                q = q * 2.07f + new Vector3(13.1f, 7.7f, 19.3f);
                amp *= 0.5f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float Fbm3D(Vector3 p, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float norm = 0f;
            Vector3 q = p;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * ValueNoise3D(q);
                norm += amp;
                q = q * 2.03f + new Vector3(5.3f, 11.7f, 3.9f);
                amp *= 0.5f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float ValueNoise3D(Vector3 p)
        {
            int ix = Mathf.FloorToInt(p.x);
            int iy = Mathf.FloorToInt(p.y);
            int iz = Mathf.FloorToInt(p.z);

            float tx = p.x - ix;
            float ty = p.y - iy;
            float tz = p.z - iz;

            float sx = tx * tx * (3f - 2f * tx);
            float sy = ty * ty * (3f - 2f * ty);
            float sz = tz * tz * (3f - 2f * tz);

            float n000 = Hash3(ix, iy, iz);
            float n100 = Hash3(ix + 1, iy, iz);
            float n010 = Hash3(ix, iy + 1, iz);
            float n110 = Hash3(ix + 1, iy + 1, iz);
            float n001 = Hash3(ix, iy, iz + 1);
            float n101 = Hash3(ix + 1, iy, iz + 1);
            float n011 = Hash3(ix, iy + 1, iz + 1);
            float n111 = Hash3(ix + 1, iy + 1, iz + 1);

            float nx00 = Mathf.Lerp(n000, n100, sx);
            float nx10 = Mathf.Lerp(n010, n110, sx);
            float nx01 = Mathf.Lerp(n001, n101, sx);
            float nx11 = Mathf.Lerp(n011, n111, sx);

            float nxy0 = Mathf.Lerp(nx00, nx10, sy);
            float nxy1 = Mathf.Lerp(nx01, nx11, sy);
            return Mathf.Lerp(nxy0, nxy1, sz);
        }

        private static float Hash3(int x, int y, int z)
        {
            float d = x * 127.1f + y * 311.7f + z * 74.7f;
            float s = Mathf.Sin(d) * 43758.5453123f;
            return s - Mathf.Floor(s);
        }

        private static float Smoothstep(float e0, float e1, float x)
        {
            float d = e1 - e0;
            float t = Mathf.Clamp01((x - e0) / (Mathf.Abs(d) < 1e-6f ? 1e-6f : d));
            return t * t * (3.0f - 2.0f * t);
        }
    }
}
