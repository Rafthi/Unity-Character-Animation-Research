using UnityEditor;
using UnityEngine;
using GenshinImpactMovementSystem;

internal static class MovementLabSetup
{
    [MenuItem("Tools/Movement/Create HFSM test player", true)]
    static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem("Tools/Movement/Create HFSM test player")]
    static void Build()
    {
        int groundLayer = LayerMask.NameToLayer("Ground");
        int playerLayer = LayerMask.NameToLayer("Player");
        
        string[] guids = AssetDatabase.FindAssets("t:PlayerSO");

        if (guids.Length == 0)
        {
            Debug.LogError("No PlayerSO asset found in the project.");
            return;
        }

        if (guids.Length > 1)
        {
            Debug.LogError("Multiple PlayerSO assets found. Check your project.");
            return;
        }

        string assetPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        var data = AssetDatabase.LoadAssetAtPath<PlayerSO>(assetPath);

        Camera camera = Camera.main;
        
        if (groundLayer < 0)
        {
            Debug.LogError("Ground layer is missing.");
            return;
        }

        if (playerLayer < 0)
        {
            Debug.LogError("Player layer is missing.");
            return;
        }

        if (!camera)
        {
            Debug.LogError("No active camera tagged MainCamera found.");
            return;
        }

        if (!data)
        {
            Debug.LogError("Failed to load PlayerSO asset.");
            return;
        }

        if (Object.FindFirstObjectByType<Player>() || GameObject.Find("HFSM Test Player"))
        {
            Debug.LogWarning("A player already exists. Use a clean MovementLab scene.");
            return;
        }
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Create HFSM test player");
        try
        {
            var root = new GameObject("HFSM Test Player");
            Undo.RegisterCreatedObjectUndo(root, "Create player");
            root.layer = playerLayer;
            var body = Undo.AddComponent<Rigidbody>(root);
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var capsule = Undo.AddComponent<CapsuleCollider>(root);
            capsule.height = 1.35f;
            capsule.center = Vector3.up * 1.125f;
            capsule.radius = .2f;

            GameObject check = new GameObject("GroundCheck");
            Undo.RegisterCreatedObjectUndo(check, "Ground sensor");
            Undo.SetTransformParent(check.transform, root.transform, "Parent sensor");
            check.layer = playerLayer;
            var box = Undo.AddComponent<BoxCollider>(check);
            box.isTrigger = true;
            box.center = Vector3.up * .1f;
            box.size = new Vector3(.25f,.2f,.25f);

            var model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Undo.RegisterCreatedObjectUndo(model, "Capsule visual");
            Undo.DestroyObjectImmediate(model.GetComponent<Collider>());
            Undo.SetTransformParent(model.transform,root.transform,"Parent visual");
            model.name = "Preview Visual";
            model.layer = playerLayer;
            model.transform.localPosition = Vector3.up * .9f;
            model.transform.localScale = new Vector3(.4f,.9f,.4f);

            Undo.AddComponent<GenshinImpactMovementSystem.PlayerInput>(root);
            var player = Undo.AddComponent<Player>(root);
            var serialized = new SerializedObject(player);
            SerializedProperty Field(string path)
            {
                string key = string.Join(".",System.Array.ConvertAll(path.Split('.'), p => "<" + p + ">k__BackingField"));
                return serialized.FindProperty(key) ?? throw new System.InvalidOperationException(key);
            }
            Field("Data").objectReferenceValue = data;
            Field("LayerData.GroundLayer").intValue = 1 << groundLayer;
            Field("ColliderUtility.TriggerColliderData.GroundCheckCollider").objectReferenceValue = box;
            Field("ColliderUtility.DefaultColliderData.Height").floatValue = 1.8f;
            Field("ColliderUtility.DefaultColliderData.CenterY").floatValue = .9f;
            Field("ColliderUtility.DefaultColliderData.Radius").floatValue = .2f;
            Field("ColliderUtility.SlopeData.StepHeightPercentage").floatValue = .25f;
            Field("ColliderUtility.SlopeData.FloatRatDistance").floatValue = 2f;
            Field("ColliderUtility.SlopeData.StepReachForce").floatValue = 25f;
            serialized.FindProperty("previewWithoutAnimator").boolValue = true;
            serialized.ApplyModifiedProperties();

            Undo.RecordObject(camera.transform, "Frame test area");
            camera.transform.SetPositionAndRotation(new Vector3(0,10,-12),Quaternion.Euler(38,0,0));
            Selection.activeGameObject = root;
            Undo.CollapseUndoOperations(group);
            Debug.Log("Player ready. Check the floor is on Ground with its surface at Y = 0. Save the scene.");
        }
        catch
        {
            Undo.RevertAllDownToGroup(group);
            throw;
        }
    }
}
