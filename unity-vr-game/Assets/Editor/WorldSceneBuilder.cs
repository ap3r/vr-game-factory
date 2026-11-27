#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRFactory.Gameplay;

namespace VRFactory.Editor
{
    /// <summary>
    /// 1-click procedural VR world generator!
    /// AI coding agents (Codex, Claude Code, Antigravity) expand or rewrite this script
    /// to turn the user's spoken/written world brief (inbox/world_brief.md) and validated
    /// Blender .glb models (Assets/Models/) into a complete playable Meta Quest 3 VR world.
    /// </summary>
    public static class WorldSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/StarterWorld.unity";
        private const string MaterialsDir = "Assets/Materials";

        [MenuItem("VR Factory/Build Starter VR World")]
        public static void BuildStarterWorld()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[VR Factory] Exit Play Mode first, then run VR Factory -> Build Starter VR World.");
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder(MaterialsDir)) AssetDatabase.CreateFolder("Assets", "Materials");

            // IMPORTANT: Always create the new scene BEFORE loading ScriptableObjects/Materials
            // so UnloadUnusedAssets() never nulls out serialized references!
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var toonMat = CreateOrLoadMaterial("M_FactoryToon", "VRFactory/ToonInk", Color.white);
            var groundMat = MakeLitMat("M_StarterGround", new Color(0.28f, 0.56f, 0.28f));
            var accentMat = MakeLitMat("M_StarterAccent", new Color(0.25f, 0.80f, 0.92f));
            var climbMat = MakeLitMat("M_StarterClimb", new Color(0.54f, 0.44f, 0.36f));
            var slideMat = MakeLitMat("M_StarterSlide", new Color(0.68f, 0.92f, 1.0f));

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.68f, 0.84f, 0.96f);
            RenderSettings.fogStartDistance = 40f;
            RenderSettings.fogEndDistance = 160f;

            // Ground Island
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "StarterGround";
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(90f, 1f, 90f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            // Example Climbable Tower (hold Grip in VR to Gorilla-Tag climb!)
            var tower = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tower.name = "ClimbableTower";
            tower.transform.position = new Vector3(-6f, 4f, 10f);
            tower.transform.localScale = new Vector3(3.2f, 8f, 3.2f);
            tower.GetComponent<Renderer>().sharedMaterial = climbMat;
            tower.AddComponent<ClimbableSurface>();

            // Example Bouncy Pad (step on or slap with VR hand!)
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "BouncyJumpPad";
            pad.transform.position = new Vector3(6f, 0.35f, 8f);
            pad.transform.localScale = new Vector3(2.8f, 0.35f, 2.8f);
            pad.GetComponent<Renderer>().sharedMaterial = accentMat;
            pad.AddComponent<BouncySurface>();

            // Example Slide Ramp
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "StarterSlideRamp";
            ramp.transform.position = new Vector3(0f, 1.8f, 18f);
            ramp.transform.rotation = Quaternion.Euler(22f, 0f, 0f);
            ramp.transform.localScale = new Vector3(4.5f, 0.4f, 12f);
            ramp.GetComponent<Renderer>().sharedMaterial = slideMat;
            var slide = ramp.AddComponent<SlideSurface>();
            slide.slideDirection = new Vector3(0f, -0.37f, -0.92f);

            // Auto-spawn any validated .glb models dropped into Assets/Models/Creatures/
            SpawnImportedModels("Assets/Models/Creatures", new Vector3(0f, 0f, 7f), toonMat);

            // Welcome 3D Sign
            var sign = new GameObject("WelcomeSign");
            sign.transform.position = new Vector3(0f, 2.8f, 5.5f);
            var tm = sign.AddComponent<TextMesh>();
            tm.text = "VR GAME FACTORY\nDescribe any world to your AI Agent\nto transform this scene!";
            tm.fontSize = 32;
            tm.characterSize = 0.055f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;

            // Player VR Rig (removes default scene camera)
            if (Camera.main != null) Object.DestroyImmediate(Camera.main.gameObject);
            BuildPlayerRig(new Vector3(0f, 1.2f, -4f));

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[VR Factory] Built {ScenePath}! Press Play on Desktop or run VR Factory -> Setup Quest 3 OpenXR & Android.");
        }

        private static void BuildPlayerRig(Vector3 spawnPos)
        {
            var player = new GameObject("VRPlayerRig");
            player.transform.position = spawnPos;

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.34f;
            cc.center = new Vector3(0f, 0f, 0f);

            var xrOffset = new GameObject("XROffset");
            xrOffset.transform.SetParent(player.transform, false);
            xrOffset.transform.localPosition = new Vector3(0f, -0.55f, 0f);

            var head = new GameObject("MainCamera");
            head.tag = "MainCamera";
            head.transform.SetParent(xrOffset.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            var cam = head.AddComponent<Camera>();
            cam.nearClipPlane = 0.06f;
            cam.farClipPlane = 260f;
            head.AddComponent<AudioListener>();

            var leftHand = CreateHandVisual("LeftHand_Anchor", xrOffset.transform, new Color(0.92f, 0.72f, 0.56f));
            var rightHand = CreateHandVisual("RightHand_Anchor", xrOffset.transform, new Color(0.92f, 0.72f, 0.56f));

            var rig = player.AddComponent<VRPlayerRig>();
            rig.xrOffset = xrOffset.transform;
            rig.headCamera = head.transform;
            rig.leftHandAnchor = leftHand;
            rig.rightHandAnchor = rightHand;
        }

        private static Transform CreateHandVisual(string handName, Transform parent, Color col)
        {
            var anchor = new GameObject(handName);
            anchor.transform.SetParent(parent, false);
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Palm";
            sphere.transform.SetParent(anchor.transform, false);
            sphere.transform.localScale = Vector3.one * 0.14f;
            Object.DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.GetComponent<Renderer>().sharedMaterial = MakeLitMat($"M_{handName}", col);
            return anchor.transform;
        }

        private static void SpawnImportedModels(string folderPath, Vector3 startPos, Material toonMat)
        {
            if (!Directory.Exists(folderPath)) return;
            string[] glbs = Directory.GetFiles(folderPath, "*.glb");
            for (int i = 0; i < glbs.Length; i++)
            {
                string assetPath = glbs[i].Replace("\\", "/");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.transform.position = startPos + new Vector3((i - (glbs.Length - 1) * 0.5f) * 3.0f, 0f, 0f);
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                {
                    if (r.sharedMaterial != null && r.sharedMaterial.name.Contains("Emissive")) continue;
                    if (toonMat != null) r.sharedMaterial = toonMat;
                }
            }
        }

        private static Material CreateOrLoadMaterial(string matName, string shaderName, Color color)
        {
            string path = $"{MaterialsDir}/{matName}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader sh = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            else m.color = color;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material MakeLitMat(string matName, Color color)
        {
            return CreateOrLoadMaterial(matName, "Universal Render Pipeline/Lit", color);
        }
    }
}
#endif
