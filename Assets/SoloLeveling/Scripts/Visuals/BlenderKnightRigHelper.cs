using System.Collections.Generic;
using SoloLeveling.Core;
using UnityEngine;

namespace SoloLeveling.Visuals
{
    /// <summary>
    /// Connects a rigged 25-bone Blender Humanoid FBX (Player_Knight / Enemy_Horned_Knight)
    /// to CharacterRigAnimator and DynamicClothChainPhysics:
    ///   - Wraps all spine, head, clavicle, arm, wrist, leg, ankle, cape (4-bone) & plume (2-bone) joints
    ///     in Unity-aligned (+X Right, +Y Up, +Z Forward) pivot transforms.
    ///   - Drops T-Pose arms straight down (+90/-90 deg Z) so 2-bone analytical Left-Arm IK and
    ///     3D melee arcs have clean singularity-free rest axes.
    ///   - Attaches Weapon_WarAxe / Weapon_HeavyMaul with a LeftHandAxeGrip IK target on the lower haft.
    /// </summary>
    public static class BlenderKnightRigHelper
    {
        public static CharacterRigAnimator AttachAndBind(
            Transform characterRoot,
            GameObject knightInstance,
            GameObject meleeWeaponPrefab,
            bool buildPlayerRangedWeapons,
            Material silverSteelMat,
            Material goldTrimMat,
            Material woodMat)
        {
            if (knightInstance == null) return null;
            knightInstance.transform.SetParent(characterRoot, false);
            knightInstance.transform.localPosition = Vector3.zero;
            knightInstance.transform.localRotation = Quaternion.identity;

            var bones = new Dictionary<string, Transform>();
            foreach (Transform t in knightInstance.GetComponentsInChildren<Transform>(true))
            {
                if (!bones.ContainsKey(t.name))
                {
                    bones[t.name] = t;
                }
            }

            var rig = characterRoot.gameObject.AddComponent<CharacterRigAnimator>();
            var clothPhys = characterRoot.gameObject.AddComponent<DynamicClothChainPhysics>();
            rig.clothPhysics = clothPhys;

            Transform WrapBone(string boneName, Quaternion worldSpacePreDrop)
            {
                if (!bones.TryGetValue(boneName, out Transform bone) || bone == null) return null;
                Transform origParent = bone.parent;
                var pivotGo = new GameObject($"Pivot_{boneName}");
                Transform pivot = pivotGo.transform;
                pivot.SetParent(origParent, false);
                pivot.position = bone.position;
                pivot.rotation = characterRoot.rotation;
                bone.SetParent(pivot, true);

                if (worldSpacePreDrop != Quaternion.identity)
                {
                    bone.SetParent(origParent, true);
                    bone.rotation = (characterRoot.rotation * worldSpacePreDrop * Quaternion.Inverse(characterRoot.rotation)) * bone.rotation;
                    pivot.position = bone.position;
                    pivot.rotation = characterRoot.rotation;
                    bone.SetParent(pivot, true);
                }

                return pivot;
            }

            // Core Spine & Head chain
            rig.bodyRoot = WrapBone("Hips", Quaternion.identity);
            rig.spinePivot = WrapBone("Spine", Quaternion.identity);
            rig.chestPivot = WrapBone("Chest", Quaternion.identity);
            rig.neckPivot = WrapBone("Neck", Quaternion.identity);
            rig.headPivot = WrapBone("Head", Quaternion.identity);

            // Clavicles & Arms — drop T-Pose arms straight down (+90/-90 deg Z) so rest bone points strictly along -Y!
            rig.leftClaviclePivot = WrapBone("LeftShoulder", Quaternion.identity);
            rig.leftArmPivot = WrapBone("LeftUpperArm", Quaternion.Euler(0f, 0f, 90f));
            rig.leftElbowPivot = WrapBone("LeftLowerArm", Quaternion.identity);
            rig.leftHandPivot = WrapBone("LeftHand", Quaternion.identity);

            rig.rightClaviclePivot = WrapBone("RightShoulder", Quaternion.identity);
            rig.rightArmPivot = WrapBone("RightUpperArm", Quaternion.Euler(0f, 0f, -90f));
            rig.rightElbowPivot = WrapBone("RightLowerArm", Quaternion.identity);
            rig.rightHandPivot = WrapBone("RightHand", Quaternion.identity);

            // Multi-joint Legs & Ankles
            rig.leftLegPivot = WrapBone("LeftUpperLeg", Quaternion.identity);
            rig.leftKneePivot = WrapBone("LeftLowerLeg", Quaternion.identity);
            rig.leftFootPivot = WrapBone("LeftFoot", Quaternion.identity);

            rig.rightLegPivot = WrapBone("RightUpperLeg", Quaternion.identity);
            rig.rightKneePivot = WrapBone("RightLowerLeg", Quaternion.identity);
            rig.rightFootPivot = WrapBone("RightFoot", Quaternion.identity);

            // Dynamic 4-bone Cape chain & 2-bone Helmet Plume chain
            var capeList = new List<Transform>();
            for (int i = 1; i <= 4; i++)
            {
                Transform cp = WrapBone($"Cape_0{i}", Quaternion.identity);
                if (cp != null) capeList.Add(cp);
            }
            clothPhys.capePivots = capeList.ToArray();

            var plumeList = new List<Transform>();
            for (int i = 1; i <= 2; i++)
            {
                Transform pp = WrapBone($"Plume_0{i}", Quaternion.identity);
                if (pp != null) plumeList.Add(pp);
            }
            clothPhys.plumePivots = plumeList.ToArray();
            clothPhys.CaptureRestPose();

            // Equip Two-Handed Melee Weapon (WarAxe or HeavyMaul) into RightHand + LeftHand IK Grip Target
            if (rig.rightHandPivot != null)
            {
                if (meleeWeaponPrefab != null)
                {
                    GameObject weaponObj = Object.Instantiate(meleeWeaponPrefab, rig.rightHandPivot, false);
                    weaponObj.name = meleeWeaponPrefab.name;
                    // Choke up slightly on the upper leather grip (Z = -0.14m back along shaft so +0.14m is in right fist)
                    weaponObj.transform.localPosition = new Vector3(0.0f, -0.03f, -0.14f);
                    weaponObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    rig.daggerVisual = weaponObj;

                    // Lower haft leather grip target (-0.28m down the shaft from origin -> 0.42m hand spacing!) for 2-Bone Left-Arm IK
                    var leftGripGo = new GameObject("LeftHandAxeGrip");
                    leftGripGo.transform.SetParent(weaponObj.transform, false);
                    leftGripGo.transform.localPosition = new Vector3(0.0f, -0.28f, 0.0f);
                    rig.twoHandLeftGripTarget = leftGripGo.transform;

                    // Crisp Blade Swing Trail at axe/maul head (+0.72m up the shaft)
                    var trailObj = new GameObject("BladeSwingTrail");
                    trailObj.transform.SetParent(weaponObj.transform, false);
                    trailObj.transform.localPosition = new Vector3(0f, 0.72f, 0f);
                    var trail = trailObj.AddComponent<TrailRenderer>();
                    trail.time = 0.22f;
                    trail.startWidth = 0.38f;
                    trail.endWidth = 0.02f;
                    trail.minVertexDistance = 0.05f;
                    trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    trail.receiveShadows = false;
                    Shader trailShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                    var tMat = new Material(trailShader);
                    tMat.color = new Color(0.94f, 0.97f, 1.0f, 0.60f);
                    trail.sharedMaterial = tMat;
                    trail.emitting = false;
                    rig.weaponSwingTrail = trail;
                }

                if (buildPlayerRangedWeapons && silverSteelMat != null)
                {
                    // Bow held in LeftHand when active!
                    Transform bowParent = rig.leftHandPivot != null ? rig.leftHandPivot : rig.rightHandPivot;
                    var bowGo = new GameObject("BowVisual");
                    bowGo.transform.SetParent(bowParent, false);
                    var bowArm = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    bowArm.transform.SetParent(bowGo.transform, false);
                    bowArm.transform.localScale = new Vector3(0.035f, 0.58f, 0.035f);
                    if (woodMat != null) bowArm.GetComponent<Renderer>().sharedMaterial = woodMat;
                    Object.DestroyImmediate(bowArm.GetComponent<Collider>());
                    bowGo.SetActive(false);
                    rig.bowVisual = bowGo;

                    var shurGo = new GameObject("ShurikenVisual");
                    shurGo.transform.SetParent(rig.rightHandPivot, false);
                    var star = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    star.transform.SetParent(shurGo.transform, false);
                    star.transform.localScale = new Vector3(0.22f, 0.02f, 0.22f);
                    star.GetComponent<Renderer>().sharedMaterial = goldTrimMat != null ? goldTrimMat : silverSteelMat;
                    Object.DestroyImmediate(star.GetComponent<Collider>());
                    shurGo.SetActive(false);
                    rig.shurikenVisual = shurGo;
                }
            }

            if (buildPlayerRangedWeapons)
            {
                rig.SetWeaponVisual(WeaponType.Melee);
            }

            rig.CaptureRestPose();
            return rig;
        }
    }
}
