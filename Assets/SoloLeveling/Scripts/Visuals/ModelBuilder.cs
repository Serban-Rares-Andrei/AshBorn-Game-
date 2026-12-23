using SoloLeveling.Core;
using UnityEngine;

namespace SoloLeveling.Visuals
{
    public static class ModelBuilder
    {
        public struct HumanoidPalette
        {
            public Material armorSteelMat;   // Primary plate armor (silver steel / dark iron)
            public Material trimGoldMat;     // Gold / brass trim bands & rivets
            public Material clothCapeMat;    // Heraldic shoulder cape / tabard
            public Material underGambesonMat;// Dark leather / chainmail under-joints
            public Material plumeMat;        // Helmet horsehair crest plume
            public Material visorGlowMat;    // Subtle visor slit / rune accent
            public Material woodHaftMat;     // Ash wood weapon shaft
        }

        public static CharacterRigAnimator BuildArmoredKnight(
            Transform parent,
            HumanoidPalette pal,
            bool buildAllSwitchableWeapons,
            WeaponType defaultWeapon = WeaponType.Melee,
            bool hasHeraldicCape = true,
            bool hasHelmPlume = true,
            bool hasLeftShield = false,
            bool hasWarlordHorns = false,
            bool useFlangedMaul = false)
        {
            var rig = parent.gameObject.AddComponent<CharacterRigAnimator>();

            // Pelvis Root (y = 0.94m above feet)
            var pelvis = CreateEmpty(parent, "PelvisRoot", new Vector3(0f, 0.94f, 0f));
            rig.bodyRoot = pelvis;

            // Padded Gambeson Hip + Armored Leather Belt & Curved Sculpted Tassets (no raw cubes!)
            CreatePrimitivePart(PrimitiveType.Sphere, pelvis, "PelvisMail", new Vector3(0f, 0.0f, 0f), new Vector3(0.36f, 0.24f, 0.26f), pal.underGambesonMat);
            CreatePrimitivePart(PrimitiveType.Cylinder, pelvis, "WarBelt", new Vector3(0f, 0.06f, 0f), new Vector3(0.42f, 0.045f, 0.31f), pal.underGambesonMat);
            CreatePrimitivePart(PrimitiveType.Sphere, pelvis, "BeltBuckleGold", new Vector3(0f, 0.06f, 0.16f), new Vector3(0.085f, 0.075f, 0.04f), pal.trimGoldMat);
            CreateArmorMeshPart(ArmorShape.CurvedTassetPlate, pelvis, "TassetPlateL", new Vector3(-0.19f, -0.07f, 0.01f), Vector3.one, pal.armorSteelMat, Quaternion.Euler(0f, 180f, 14f));
            CreateArmorMeshPart(ArmorShape.CurvedTassetPlate, pelvis, "TassetPlateR", new Vector3(0.19f, -0.07f, 0.01f), Vector3.one, pal.armorSteelMat, Quaternion.Euler(0f, 0f, -14f));

            // Spine / Chest Pivot (allows torso coil during axe swings!)
            var spine = CreateEmpty(pelvis, "SpinePivot", new Vector3(0f, 0.08f, 0f));
            rig.spinePivot = spine;

            // Sculpted Domed Knight Cuirass Breastplate + Gold Trim Band
            CreateArmorMeshPart(ArmorShape.CuirassBreastplate, spine, "SteelCuirass", new Vector3(0f, 0.22f, 0f), new Vector3(1.02f, 1.0f, 1.02f), pal.armorSteelMat);
            CreatePrimitivePart(PrimitiveType.Cylinder, spine, "ChestGoldBand", new Vector3(0f, 0.34f, 0f), new Vector3(0.46f, 0.018f, 0.34f), pal.trimGoldMat);
            CreatePrimitivePart(PrimitiveType.Cylinder, spine, "NeckGorget", new Vector3(0f, 0.53f, 0f), new Vector3(0.26f, 0.05f, 0.26f), pal.armorSteelMat);

            // Asymmetrical Draped Heraldic Shoulder Cape (billowing cloth mesh!)
            if (hasHeraldicCape)
            {
                var capePivot = CreateEmpty(spine, "HeraldicCapePivot", new Vector3(-0.06f, 0.52f, -0.14f));
                capePivot.localRotation = Quaternion.Euler(7f, 4f, 3f);
                rig.capeOrTailPivot = capePivot;

                var capeCloth = CreateArmorMeshPart(ArmorShape.HeraldicCapeCloth, capePivot, "HeraldicCapeCloth", Vector3.zero, new Vector3(1.02f, 1.02f, 1.0f), pal.clothCapeMat);
                capeCloth.AddComponent<ClothWaveAnimator>();

                // Gold Cloak Clasp Brooch on Left Chest
                CreatePrimitivePart(PrimitiveType.Cylinder, spine, "CloakBrooch", new Vector3(-0.14f, 0.46f, 0.14f), new Vector3(0.08f, 0.02f, 0.08f), pal.trimGoldMat, Quaternion.Euler(75f, 0f, 0f));
            }

            // Sculpted Visored Knight Sallet Helmet + Plume / Warlord Horns
            var head = CreateEmpty(spine, "HeadPivot", new Vector3(0f, 0.57f, 0f));
            rig.headPivot = head;
            CreateArmorMeshPart(ArmorShape.KnightSalletHelm, head, "KnightSalletHelm", new Vector3(0f, 0.10f, 0f), Vector3.one, pal.armorSteelMat);
            CreatePrimitivePart(PrimitiveType.Cube, head, "VisorSlit", new Vector3(0f, 0.19f, 0.175f), new Vector3(0.19f, 0.022f, 0.04f), pal.visorGlowMat);
            CreatePrimitivePart(PrimitiveType.Cylinder, head, "HelmGoldTrim", new Vector3(0f, 0.24f, 0.0f), new Vector3(0.335f, 0.012f, 0.36f), pal.trimGoldMat);

            if (hasHelmPlume)
            {
                CreatePrimitivePart(PrimitiveType.Sphere, head, "PlumeSocket", new Vector3(0f, 0.43f, -0.02f), new Vector3(0.07f, 0.07f, 0.09f), pal.trimGoldMat);
                CreatePrimitivePart(PrimitiveType.Capsule, head, "PlumeArch", new Vector3(0f, 0.45f, -0.14f), new Vector3(0.09f, 0.16f, 0.09f), pal.plumeMat, Quaternion.Euler(68f, 0f, 0f));
                CreatePrimitivePart(PrimitiveType.Capsule, head, "PlumeTail", new Vector3(0f, 0.35f, -0.27f), new Vector3(0.10f, 0.19f, 0.08f), pal.plumeMat, Quaternion.Euler(24f, 0f, 0f));
            }

            if (hasWarlordHorns)
            {
                CreateArmorMeshPart(ArmorShape.CurvedWarHorn, head, "WarlordHornR", new Vector3(0.13f, 0.22f, 0.02f), Vector3.one, pal.underGambesonMat);
                CreateArmorMeshPart(ArmorShape.CurvedWarHorn, head, "WarlordHornL", new Vector3(-0.13f, 0.22f, 0.02f), new Vector3(-1f, 1f, 1f), pal.underGambesonMat);
                // Skull-visor vertical teeth bars
                for (int b = -1; b <= 1; b++)
                {
                    CreatePrimitivePart(PrimitiveType.Cube, head, $"SkullTooth_{b}", new Vector3(b * 0.045f, 0.11f, 0.18f), new Vector3(0.022f, 0.09f, 0.03f), pal.trimGoldMat);
                }
            }

            // Multi-Joint Left Arm (Shoulder -> Pauldron -> Upper Arm -> Elbow Couter -> Forearm Vambrace -> Gauntlet)
            BuildArticulatedArm(
                spine,
                isLeft: true,
                pal,
                hasSpikes: hasWarlordHorns,
                out Transform leftShoulder,
                out Transform leftElbow,
                out Transform leftHand);
            rig.leftArmPivot = leftShoulder;
            rig.leftElbowPivot = leftElbow;

            // Multi-Joint Right Arm
            BuildArticulatedArm(
                spine,
                isLeft: false,
                pal,
                hasSpikes: hasWarlordHorns,
                out Transform rightShoulder,
                out Transform rightElbow,
                out Transform rightHand);
            rig.rightArmPivot = rightShoulder;
            rig.rightElbowPivot = rightElbow;

            // Optional Round Knight Shield on Left Forearm (for Silver Templar Knights!)
            if (hasLeftShield)
            {
                var shieldRoot = CreateEmpty(leftElbow, "KnightShield", new Vector3(-0.08f, -0.18f, 0.06f));
                shieldRoot.localRotation = Quaternion.Euler(0f, -75f, 0f);
                CreateArmorMeshPart(ArmorShape.RoundShieldDomed, shieldRoot, "ShieldBody", Vector3.zero, Vector3.one, pal.clothCapeMat);
                CreatePrimitivePart(PrimitiveType.Cylinder, shieldRoot, "ShieldRimBoss", new Vector3(0f, 0f, 0.09f), new Vector3(0.18f, 0.03f, 0.18f), pal.trimGoldMat, Quaternion.Euler(90f, 0f, 0f));
            }

            // Multi-Joint Left & Right Armored Legs (Hip -> Thigh Cuisse -> Knee Poleyn -> Shin Greave -> Sabaton Boot)
            BuildArticulatedLeg(pelvis, isLeft: true, pal, out Transform leftHip, out Transform leftKnee);
            rig.leftLegPivot = leftHip;
            rig.leftKneePivot = leftKnee;

            BuildArticulatedLeg(pelvis, isLeft: false, pal, out Transform rightHip, out Transform rightKnee);
            rig.rightLegPivot = rightHip;
            rig.rightKneePivot = rightKnee;

            // Weapons in Hands + Blade-Tip Swing Trail!
            if (buildAllSwitchableWeapons)
            {
                rig.daggerVisual = BuildBeardedWarAxe(rightHand, pal.armorSteelMat, pal.trimGoldMat, pal.woodHaftMat, out TrailRenderer trail);
                rig.weaponSwingTrail = trail;
                rig.bowVisual = BuildWarBow(leftHand, pal.woodHaftMat, pal.visorGlowMat, pal.armorSteelMat);
                rig.shurikenVisual = BuildShurikenStar(rightHand, new Vector3(0f, -0.04f, 0.10f), 0.34f, pal.armorSteelMat, pal.visorGlowMat);
                rig.SetWeaponVisual(defaultWeapon);
            }
            else if (defaultWeapon == WeaponType.Melee)
            {
                if (useFlangedMaul)
                {
                    rig.daggerVisual = BuildFlangedWarMaul(rightHand, pal.armorSteelMat, pal.trimGoldMat, pal.woodHaftMat, out TrailRenderer trail);
                    rig.weaponSwingTrail = trail;
                }
                else
                {
                    rig.daggerVisual = BuildBeardedWarAxe(rightHand, pal.armorSteelMat, pal.trimGoldMat, pal.woodHaftMat, out TrailRenderer trail);
                    rig.weaponSwingTrail = trail;
                }
            }
            else if (defaultWeapon == WeaponType.Bow)
            {
                rig.bowVisual = BuildWarBow(leftHand, pal.woodHaftMat, pal.visorGlowMat, pal.armorSteelMat);
            }
            else if (defaultWeapon == WeaponType.Shuriken)
            {
                rig.shurikenVisual = BuildShurikenStar(rightHand, new Vector3(0f, -0.04f, 0.10f), 0.34f, pal.armorSteelMat, pal.visorGlowMat);
            }

            return rig;
        }

        private static void BuildArticulatedArm(
            Transform spine,
            bool isLeft,
            HumanoidPalette pal,
            bool hasSpikes,
            out Transform shoulderPivot,
            out Transform elbowPivot,
            out Transform handSocket)
        {
            float sign = isLeft ? -1f : 1f;
            shoulderPivot = CreateEmpty(spine, isLeft ? "LeftShoulderPivot" : "RightShoulderPivot", new Vector3(sign * 0.28f, 0.44f, 0f));

            // Layered Knight Pauldron + Gold Trim
            var pauldron = CreateArmorMeshPart(ArmorShape.PauldronDome, shoulderPivot, "Pauldron", new Vector3(sign * 0.03f, 0.02f, 0f), new Vector3(1.05f, 1.05f, 1.05f), pal.armorSteelMat);
            pauldron.transform.localRotation = Quaternion.Euler(0f, isLeft ? 180f : 0f, isLeft ? 10f : -10f);
            CreatePrimitivePart(PrimitiveType.Cylinder, shoulderPivot, "PauldronTrim", new Vector3(sign * 0.04f, -0.04f, 0f), new Vector3(0.22f, 0.014f, 0.23f), pal.trimGoldMat, Quaternion.Euler(0f, 0f, sign * -18f));

            if (hasSpikes)
            {
                CreatePrimitivePart(PrimitiveType.Cube, shoulderPivot, "PauldronSpike1", new Vector3(sign * 0.12f, 0.16f, 0f), new Vector3(0.035f, 0.18f, 0.04f), pal.underGambesonMat, Quaternion.Euler(0f, 0f, sign * -24f));
                CreatePrimitivePart(PrimitiveType.Cube, shoulderPivot, "PauldronSpike2", new Vector3(sign * 0.16f, 0.09f, -0.04f), new Vector3(0.03f, 0.14f, 0.035f), pal.underGambesonMat, Quaternion.Euler(-12f, 0f, sign * -42f));
            }

            // Upper Arm Rerebrace
            CreateArmorMeshPart(ArmorShape.LimbPlateSegment, shoulderPivot, "UpperArmPlate", new Vector3(0f, -0.14f, 0f), new Vector3(0.78f, 0.26f, 0.78f), pal.armorSteelMat);

            // Elbow Pivot + Rounded Steel Couter
            elbowPivot = CreateEmpty(shoulderPivot, isLeft ? "LeftElbowPivot" : "RightElbowPivot", new Vector3(0f, -0.27f, 0f));
            CreatePrimitivePart(PrimitiveType.Sphere, elbowPivot, "ElbowCouter", Vector3.zero, new Vector3(0.14f, 0.13f, 0.15f), pal.armorSteelMat);

            // Forearm Vambrace
            CreateArmorMeshPart(ArmorShape.LimbPlateSegment, elbowPivot, "ForearmVambrace", new Vector3(0f, -0.14f, 0f), new Vector3(0.74f, 0.26f, 0.74f), pal.armorSteelMat);

            // Armored Gauntlet Hand
            handSocket = CreateEmpty(elbowPivot, isLeft ? "LeftHandSocket" : "RightHandSocket", new Vector3(0f, -0.28f, 0f));
            CreatePrimitivePart(PrimitiveType.Sphere, handSocket, "Gauntlet", Vector3.zero, new Vector3(0.115f, 0.125f, 0.125f), pal.armorSteelMat);
        }

        private static void BuildArticulatedLeg(
            Transform pelvis,
            bool isLeft,
            HumanoidPalette pal,
            out Transform hipPivot,
            out Transform kneePivot)
        {
            float sign = isLeft ? -1f : 1f;
            hipPivot = CreateEmpty(pelvis, isLeft ? "LeftHipPivot" : "RightHipPivot", new Vector3(sign * 0.125f, -0.05f, 0f));

            // Upper Thigh Cuisse Plate
            CreatePrimitivePart(PrimitiveType.Sphere, hipPivot, "HipJointMail", Vector3.zero, new Vector3(0.16f, 0.16f, 0.16f), pal.underGambesonMat);
            CreateArmorMeshPart(ArmorShape.LimbPlateSegment, hipPivot, "ThighCuisse", new Vector3(0f, -0.21f, 0f), new Vector3(1.08f, 0.40f, 1.08f), pal.armorSteelMat);

            // Knee Joint + Winged Steel Knee Poleyn
            kneePivot = CreateEmpty(hipPivot, isLeft ? "LeftKneePivot" : "RightKneePivot", new Vector3(0f, -0.42f, 0f));
            CreatePrimitivePart(PrimitiveType.Sphere, kneePivot, "KneePoleyn", new Vector3(0f, 0f, 0.03f), new Vector3(0.17f, 0.16f, 0.18f), pal.armorSteelMat);
            CreatePrimitivePart(PrimitiveType.Cylinder, kneePivot, "KneeGoldBand", new Vector3(0f, -0.03f, 0.01f), new Vector3(0.165f, 0.012f, 0.17f), pal.trimGoldMat);

            // Shin Greave
            CreateArmorMeshPart(ArmorShape.LimbPlateSegment, kneePivot, "ShinGreave", new Vector3(0f, -0.21f, 0f), new Vector3(0.95f, 0.38f, 0.98f), pal.armorSteelMat);

            // Sculpted Contoured Sabaton Boot (zero blocky cubes!)
            CreatePrimitivePart(PrimitiveType.Sphere, kneePivot, "AnkleGuard", new Vector3(0f, -0.41f, 0f), new Vector3(0.13f, 0.12f, 0.14f), pal.underGambesonMat);
            CreateArmorMeshPart(ArmorShape.SabatonBoot, kneePivot, "SabatonBoot", new Vector3(0f, -0.50f, 0.03f), Vector3.one, pal.armorSteelMat);
        }

        public static GameObject BuildBeardedWarAxe(
            Transform handParent,
            Material steelMat,
            Material brassMat,
            Material woodMat,
            out TrailRenderer bladeTrail)
        {
            var root = CreateEmpty(handParent, "BeardedWarAxe", new Vector3(0f, -0.02f, 0.04f));
            root.localRotation = Quaternion.Euler(78f, 0f, 0f);

            // Long Ash-Wood Haft + Leather/Brass Grip Rings (matches WAR AXE 3.60 kg in screenshot!)
            CreatePrimitivePart(PrimitiveType.Cylinder, root, "AshWoodHaft", new Vector3(0f, 0.34f, 0f), new Vector3(0.044f, 0.68f, 0.044f), woodMat);
            CreatePrimitivePart(PrimitiveType.Sphere, root, "PommelCap", new Vector3(0f, -0.35f, 0f), new Vector3(0.075f, 0.075f, 0.075f), brassMat);
            CreatePrimitivePart(PrimitiveType.Cylinder, root, "GripCollar", new Vector3(0f, 0.16f, 0f), new Vector3(0.054f, 0.03f, 0.054f), brassMat);
            CreatePrimitivePart(PrimitiveType.Cube, root, "AxeSocket", new Vector3(0f, 0.80f, 0.01f), new Vector3(0.068f, 0.18f, 0.085f), steelMat);
            CreatePrimitivePart(PrimitiveType.Cube, root, "TopSpike", new Vector3(0f, 1.04f, 0f), new Vector3(0.032f, 0.14f, 0.042f), steelMat);
            CreatePrimitivePart(PrimitiveType.Cube, root, "BackSpike", new Vector3(0f, 0.82f, -0.10f), new Vector3(0.028f, 0.05f, 0.14f), steelMat, Quaternion.Euler(-15f, 0f, 0f));

            // Sculpted Bearded Crescent Steel Axe Head
            CreateArmorMeshPart(ArmorShape.BeardedAxeBlade, root, "BeardedAxeBlade", new Vector3(0f, 0.82f, 0.02f), Vector3.one, steelMat);

            // Real-time Steel Swing Ribbon attached directly to the cutting edge!
            var tipGo = new GameObject("AxeEdgeTrailTip");
            tipGo.transform.SetParent(root, false);
            tipGo.transform.localPosition = new Vector3(0f, 0.84f, 0.42f);
            bladeTrail = AttachWeaponRibbonTrail(tipGo, new Color(0.88f, 0.94f, 1f, 0.72f), 0.28f);

            return root.gameObject;
        }

        public static GameObject BuildFlangedWarMaul(
            Transform handParent,
            Material steelMat,
            Material brassMat,
            Material woodMat,
            out TrailRenderer maulTrail)
        {
            var root = CreateEmpty(handParent, "HeavyWarMaul", new Vector3(0f, -0.02f, 0.04f));
            root.localRotation = Quaternion.Euler(78f, 0f, 0f);

            CreatePrimitivePart(PrimitiveType.Cylinder, root, "WoodShaft", new Vector3(0f, 0.36f, 0f), new Vector3(0.048f, 0.70f, 0.048f), woodMat);
            CreatePrimitivePart(PrimitiveType.Sphere, root, "Pommel", new Vector3(0f, -0.35f, 0f), new Vector3(0.08f, 0.08f, 0.08f), brassMat);
            CreatePrimitivePart(PrimitiveType.Cylinder, root, "NeckBand", new Vector3(0f, 0.72f, 0f), new Vector3(0.068f, 0.06f, 0.068f), brassMat);
            CreateArmorMeshPart(ArmorShape.FlangedMaceHead, root, "FlangedMaulHead", new Vector3(0f, 0.92f, 0f), new Vector3(1.15f, 1.15f, 1.15f), steelMat);

            var tipGo = new GameObject("MaulTrailTip");
            tipGo.transform.SetParent(root, false);
            tipGo.transform.localPosition = new Vector3(0f, 0.95f, 0.16f);
            maulTrail = AttachWeaponRibbonTrail(tipGo, new Color(0.95f, 0.75f, 0.55f, 0.65f), 0.24f);
            return root.gameObject;
        }

        public static GameObject BuildWarBow(Transform handParent, Material woodMat, Material stringMat, Material steelMat)
        {
            var root = CreateEmpty(handParent, "HunterWarBow", new Vector3(0f, -0.02f, 0.06f));
            root.localRotation = Quaternion.Euler(85f, 0f, 0f);

            CreatePrimitivePart(PrimitiveType.Cylinder, root, "SteelRiser", Vector3.zero, new Vector3(0.052f, 0.18f, 0.052f), steelMat);
            CreatePrimitivePart(PrimitiveType.Cube, root, "UpperLimb", new Vector3(0f, 0.38f, -0.09f), new Vector3(0.042f, 0.52f, 0.052f), woodMat, Quaternion.Euler(-22f, 0f, 0f));
            CreatePrimitivePart(PrimitiveType.Cube, root, "LowerLimb", new Vector3(0f, -0.38f, -0.09f), new Vector3(0.042f, 0.52f, 0.052f), woodMat, Quaternion.Euler(22f, 0f, 0f));
            CreatePrimitivePart(PrimitiveType.Cylinder, root, "BowString", new Vector3(0f, 0f, -0.20f), new Vector3(0.012f, 0.58f, 0.012f), stringMat);
            return root.gameObject;
        }

        public static GameObject BuildShurikenStar(Transform parent, Vector3 localPos, float scale, Material bladeMat, Material accentMat)
        {
            var root = CreateEmpty(parent, "SteelShurikenStar", localPos);
            CreatePrimitivePart(PrimitiveType.Cube, root, "BladeNS", Vector3.zero, new Vector3(0.11f * scale, 0.025f * scale, 1.0f * scale), bladeMat, Quaternion.Euler(0f, 45f, 0f));
            CreatePrimitivePart(PrimitiveType.Cube, root, "BladeEW", Vector3.zero, new Vector3(1.0f * scale, 0.025f * scale, 0.11f * scale), bladeMat, Quaternion.Euler(0f, 45f, 0f));
            CreatePrimitivePart(PrimitiveType.Cube, root, "BladeDiag1", Vector3.zero, new Vector3(0.09f * scale, 0.022f * scale, 0.95f * scale), bladeMat);
            CreatePrimitivePart(PrimitiveType.Cube, root, "BladeDiag2", Vector3.zero, new Vector3(0.95f * scale, 0.022f * scale, 0.09f * scale), bladeMat);
            CreatePrimitivePart(PrimitiveType.Cylinder, root, "CoreRing", Vector3.zero, new Vector3(0.22f * scale, 0.032f * scale, 0.22f * scale), accentMat);
            return root.gameObject;
        }

        public static GameObject BuildArrowProjectileMesh(Vector3 worldPos, Material woodMat, Material steelTipMat)
        {
            var go = new GameObject("WarArrow");
            go.transform.position = worldPos;
            CreatePrimitivePart(PrimitiveType.Cube, go.transform, "Shaft", Vector3.zero, new Vector3(0.046f, 0.046f, 1.15f), woodMat);
            CreatePrimitivePart(PrimitiveType.Cube, go.transform, "Broadhead1", new Vector3(0f, 0f, 0.58f), new Vector3(0.12f, 0.024f, 0.24f), steelTipMat);
            CreatePrimitivePart(PrimitiveType.Cube, go.transform, "Broadhead2", new Vector3(0f, 0f, 0.58f), new Vector3(0.024f, 0.12f, 0.24f), steelTipMat);
            CreatePrimitivePart(PrimitiveType.Cube, go.transform, "FletchingH", new Vector3(0f, 0f, -0.50f), new Vector3(0.14f, 0.024f, 0.22f), steelTipMat);
            CreatePrimitivePart(PrimitiveType.Cube, go.transform, "FletchingV", new Vector3(0f, 0f, -0.50f), new Vector3(0.024f, 0.14f, 0.22f), steelTipMat);
            return go;
        }

        public static Transform BuildDetailedTrainingDummy(
            Transform parent,
            Material stoneMat,
            Material woodMat,
            Material burlapMat,
            Material ropeMat,
            Material ironMat,
            Material chestTargetMat = null)
        {
            CreatePrimitivePart(PrimitiveType.Cylinder, parent, "StoneBase", new Vector3(0f, 0.08f, 0f), new Vector3(1.25f, 0.08f, 1.25f), stoneMat);
            CreatePrimitivePart(PrimitiveType.Cylinder, parent, "IronCollar", new Vector3(0f, 0.20f, 0f), new Vector3(0.42f, 0.08f, 0.42f), ironMat);

            var pivot = CreateEmpty(parent, "WobblePivot", new Vector3(0f, 0.22f, 0f));
            CreatePrimitivePart(PrimitiveType.Cylinder, pivot, "OakCenterPost", new Vector3(0f, 0.95f, 0f), new Vector3(0.20f, 0.95f, 0.20f), woodMat);

            CreatePrimitivePart(PrimitiveType.Cylinder, pivot, "BurlapTorso", new Vector3(0f, 1.08f, 0f), new Vector3(0.66f, 0.52f, 0.58f), burlapMat);
            if (chestTargetMat != null)
            {
                CreatePrimitivePart(PrimitiveType.Cylinder, pivot, "PaintedChestTarget", new Vector3(0f, 1.14f, -0.28f), new Vector3(0.42f, 0.025f, 0.42f), chestTargetMat, Quaternion.Euler(90f, 0f, 0f));
            }
            CreatePrimitivePart(PrimitiveType.Cylinder, pivot, "RopeWaistBelt", new Vector3(0f, 0.72f, 0f), new Vector3(0.69f, 0.06f, 0.61f), ropeMat);
            CreatePrimitivePart(PrimitiveType.Cylinder, pivot, "NeckCollarRope", new Vector3(0f, 1.56f, 0f), new Vector3(0.36f, 0.05f, 0.36f), ropeMat);

            // Armored Knight Practice Pauldrons & Wooden Cross-Arms on the Dummy!
            CreatePrimitivePart(PrimitiveType.Cylinder, pivot, "WoodenCrossArms", new Vector3(0f, 1.34f, 0f), new Vector3(0.15f, 0.92f, 0.15f), woodMat, Quaternion.Euler(0f, 0f, 90f));
            CreatePrimitivePart(PrimitiveType.Cylinder, pivot, "LeftStrikePad", new Vector3(-0.64f, 1.34f, 0f), new Vector3(0.24f, 0.18f, 0.24f), ropeMat, Quaternion.Euler(0f, 0f, 90f));
            CreatePrimitivePart(PrimitiveType.Cylinder, pivot, "RightStrikePad", new Vector3(0.64f, 1.34f, 0f), new Vector3(0.24f, 0.18f, 0.24f), ropeMat, Quaternion.Euler(0f, 0f, 90f));
            CreateArmorMeshPart(ArmorShape.PauldronDome, pivot, "DummyPauldronL", new Vector3(-0.34f, 1.44f, 0f), new Vector3(-1.1f, 1.1f, 1.1f), ironMat);
            CreateArmorMeshPart(ArmorShape.PauldronDome, pivot, "DummyPauldronR", new Vector3(0.34f, 1.44f, 0f), new Vector3(1.1f, 1.1f, 1.1f), ironMat);

            CreatePrimitivePart(PrimitiveType.Sphere, pivot, "BurlapHead", new Vector3(0f, 1.78f, 0f), new Vector3(0.42f, 0.46f, 0.42f), burlapMat);
            CreateArmorMeshPart(ArmorShape.KnightSalletHelm, pivot, "PracticeSteelHelm", new Vector3(0f, 1.74f, 0f), new Vector3(1.32f, 1.25f, 1.32f), ironMat);

            return pivot;
        }

        public static CharacterRigAnimator BuildMonsterModel(
            Transform parent,
            int speciesIndex,
            Material hideOrCapeMat,
            Material darkIronMat,
            Material woodMat,
            Material eyeGlowMat,
            Material silverSteelMat,
            Material goldTrimMat)
        {
            switch (speciesIndex)
            {
                case 0: // E-Rank Armored Goblin Marauder
                {
                    parent.localScale = Vector3.one * 0.84f;
                    var pal = new HumanoidPalette
                    {
                        armorSteelMat = darkIronMat,
                        trimGoldMat = woodMat,
                        clothCapeMat = hideOrCapeMat,
                        underGambesonMat = hideOrCapeMat,
                        plumeMat = hideOrCapeMat,
                        visorGlowMat = eyeGlowMat,
                        woodHaftMat = woodMat
                    };
                    return BuildArmoredKnight(parent, pal, false, WeaponType.Melee, false, false, false, false, true);
                }

                case 1: // D-Rank Iron-Fang Dire Wolf (Quadruped)
                {
                    var rig = parent.gameObject.AddComponent<CharacterRigAnimator>();
                    rig.isQuadruped = true;
                    var body = CreateEmpty(parent, "WolfBody", new Vector3(0f, 0.72f, 0f));
                    rig.bodyRoot = body;

                    CreatePrimitivePart(PrimitiveType.Capsule, body, "WolfTorso", Vector3.zero, new Vector3(0.46f, 0.62f, 0.44f), hideOrCapeMat, Quaternion.Euler(90f, 0f, 0f));
                    CreatePrimitivePart(PrimitiveType.Sphere, body, "ManeChest", new Vector3(0f, 0.08f, 0.34f), new Vector3(0.56f, 0.52f, 0.48f), hideOrCapeMat);
                    CreateArmorMeshPart(ArmorShape.PauldronDome, body, "BackArmorPlate", new Vector3(0f, 0.24f, 0.14f), new Vector3(1.5f, 0.8f, 1.8f), darkIronMat, Quaternion.Euler(0f, 90f, 0f));

                    var head = CreateEmpty(body, "WolfHead", new Vector3(0f, 0.26f, 0.58f));
                    rig.headPivot = head;
                    CreatePrimitivePart(PrimitiveType.Sphere, head, "Skull", Vector3.zero, new Vector3(0.36f, 0.34f, 0.40f), hideOrCapeMat);
                    CreatePrimitivePart(PrimitiveType.Cube, head, "Snout", new Vector3(0f, -0.05f, 0.24f), new Vector3(0.20f, 0.16f, 0.28f), hideOrCapeMat);
                    CreatePrimitivePart(PrimitiveType.Cube, head, "EarL", new Vector3(-0.12f, 0.22f, -0.04f), new Vector3(0.08f, 0.20f, 0.10f), hideOrCapeMat, Quaternion.Euler(12f, 0f, 12f));
                    CreatePrimitivePart(PrimitiveType.Cube, head, "EarR", new Vector3(0.12f, 0.22f, -0.04f), new Vector3(0.08f, 0.20f, 0.10f), hideOrCapeMat, Quaternion.Euler(12f, 0f, -12f));
                    CreatePrimitivePart(PrimitiveType.Sphere, head, "EyeL", new Vector3(-0.10f, 0.06f, 0.16f), new Vector3(0.055f, 0.038f, 0.04f), eyeGlowMat);
                    CreatePrimitivePart(PrimitiveType.Sphere, head, "EyeR", new Vector3(0.10f, 0.06f, 0.16f), new Vector3(0.055f, 0.038f, 0.04f), eyeGlowMat);

                    rig.leftArmPivot = CreateSimpleLimb(body, "FrontLegL", new Vector3(-0.18f, -0.10f, 0.36f), new Vector3(0.13f, 0.30f, 0.13f), -0.28f, hideOrCapeMat);
                    rig.rightArmPivot = CreateSimpleLimb(body, "FrontLegR", new Vector3(0.18f, -0.10f, 0.36f), new Vector3(0.13f, 0.30f, 0.13f), -0.28f, hideOrCapeMat);
                    rig.leftLegPivot = CreateSimpleLimb(body, "BackLegL", new Vector3(-0.18f, -0.10f, -0.38f), new Vector3(0.14f, 0.30f, 0.14f), -0.28f, hideOrCapeMat);
                    rig.rightLegPivot = CreateSimpleLimb(body, "BackLegR", new Vector3(0.18f, -0.10f, -0.38f), new Vector3(0.14f, 0.30f, 0.14f), -0.28f, hideOrCapeMat);

                    var tail = CreateEmpty(body, "WolfTail", new Vector3(0f, 0.10f, -0.58f));
                    rig.capeOrTailPivot = tail;
                    CreatePrimitivePart(PrimitiveType.Capsule, tail, "TailMesh", new Vector3(0f, -0.12f, -0.22f), new Vector3(0.13f, 0.28f, 0.13f), hideOrCapeMat, Quaternion.Euler(55f, 0f, 0f));
                    return rig;
                }

                case 2: // C-Rank Ironclad Berserker Brute (Horned helm + War Axe)
                {
                    parent.localScale = new Vector3(1.22f, 1.18f, 1.22f);
                    var pal = new HumanoidPalette
                    {
                        armorSteelMat = darkIronMat,
                        trimGoldMat = goldTrimMat,
                        clothCapeMat = hideOrCapeMat,
                        underGambesonMat = hideOrCapeMat,
                        plumeMat = hideOrCapeMat,
                        visorGlowMat = eyeGlowMat,
                        woodHaftMat = woodMat
                    };
                    return BuildArmoredKnight(parent, pal, false, WeaponType.Melee, true, false, false, true, false);
                }

                case 3: // B-Rank Runic Stone Colossus
                {
                    parent.localScale = new Vector3(1.38f, 1.35f, 1.38f);
                    var pal = new HumanoidPalette
                    {
                        armorSteelMat = hideOrCapeMat,
                        trimGoldMat = eyeGlowMat,
                        clothCapeMat = darkIronMat,
                        underGambesonMat = darkIronMat,
                        plumeMat = eyeGlowMat,
                        visorGlowMat = eyeGlowMat,
                        woodHaftMat = darkIronMat
                    };
                    return BuildArmoredKnight(parent, pal, false, WeaponType.Melee, false, false, true, false, true);
                }

                case 4: // A-Rank Crimson Templar Knight (Matches Silver & Red Shield+Maul Knight in xQc screenshot!)
                {
                    parent.localScale = Vector3.one * 1.08f;
                    var pal = new HumanoidPalette
                    {
                        armorSteelMat = silverSteelMat,
                        trimGoldMat = goldTrimMat,
                        clothCapeMat = hideOrCapeMat, // Crimson Heraldic Banner cloth!
                        underGambesonMat = darkIronMat,
                        plumeMat = hideOrCapeMat,     // Crimson plume!
                        visorGlowMat = darkIronMat,
                        woodHaftMat = woodMat
                    };
                    return BuildArmoredKnight(parent, pal, false, WeaponType.Melee, true, true, true, false, true);
                }

                default: // 5: S-Rank Ultimate Boss: THE HOLLOW SOVEREIGN (Matches Black-Iron Spiked Horned Skull-Visor Warlord in xQc screenshot!)
                {
                    parent.localScale = Vector3.one * 1.65f;
                    var pal = new HumanoidPalette
                    {
                        armorSteelMat = darkIronMat,
                        trimGoldMat = silverSteelMat, // Silver skull-visor mask contrast!
                        clothCapeMat = hideOrCapeMat, // Tattered dark crimson-black war cape!
                        underGambesonMat = darkIronMat,
                        plumeMat = hideOrCapeMat,
                        visorGlowMat = eyeGlowMat,
                        woodHaftMat = woodMat
                    };
                    return BuildArmoredKnight(parent, pal, false, WeaponType.Melee, true, false, false, true, false);
                }
            }
        }

        private static TrailRenderer AttachWeaponRibbonTrail(GameObject tipObj, Color col, float width)
        {
            var trail = tipObj.AddComponent<TrailRenderer>();
            trail.time = 0.14f;
            trail.startWidth = width;
            trail.endWidth = 0.01f;
            trail.minVertexDistance = 0.04f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            mat.SetColor("_BaseColor", col);
            mat.color = col;
            trail.material = mat;
            trail.startColor = col;
            trail.endColor = new Color(col.r, col.g, col.b, 0f);
            trail.emitting = false;
            return trail;
        }

        private static Transform CreateSimpleLimb(Transform parent, string name, Vector3 pivotPos, Vector3 capsuleScale, float offsetY, Material mat)
        {
            var piv = CreateEmpty(parent, name, pivotPos);
            CreatePrimitivePart(PrimitiveType.Capsule, piv, "Mesh", new Vector3(0f, offsetY, 0f), capsuleScale, mat);
            return piv;
        }

        private static Transform CreateEmpty(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        public static GameObject CreateArmorMeshPart(
            ArmorShape shape,
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            Quaternion? localRot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            if (localRot.HasValue) go.transform.localRotation = localRot.Value;
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = ArmorMeshLibrary.GetMesh(shape);
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;

            var part = go.AddComponent<ProceduralArmorPart>();
            part.shape = shape;
            return go;
        }

        public static GameObject CreatePrimitivePart(
            PrimitiveType type,
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            Quaternion? localRot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            if (localRot.HasValue) go.transform.localRotation = localRot.Value;
            go.transform.localScale = localScale;

            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }

            var rend = go.GetComponent<Renderer>();
            if (rend != null && mat != null) rend.sharedMaterial = mat;
            return go;
        }

        // Backwards-compatible alias used by scene architecture helpers
        public static GameObject CreatePart(
            PrimitiveType type,
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            Quaternion? localRot = null)
        {
            return CreatePrimitivePart(type, parent, name, localPos, localScale, mat, localRot);
        }
    }
}
