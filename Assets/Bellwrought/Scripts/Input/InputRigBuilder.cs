// Bellwrought.Input — runtime construction of the InputRig hierarchy, shared by the editor prefab generator (D-017) and
// PlayMode tests so both build the same object. Component names are the contract B6's scene generator wires against:
//   InputRig (root)  → Bellwrought.Input.InputRig  (IInputSource; serialized: actions, simulationDriver, cameraFrameSource, aimOrigin, floorY)
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bellwrought.Input
{
    public static class InputRigBuilder
    {
        /// <summary>Editor authoring: adds the component and sets its serialized asset reference; nothing runs.</summary>
        public static InputRig BuildForAuthoring(GameObject root, InputActionAsset asset)
        {
            InputRig rig = root.GetComponent<InputRig>();
            if (rig == null) rig = root.AddComponent<InputRig>();
            rig.AuthorSerializedReferences(asset);
            return rig;
        }

        /// <summary>Runtime/tests: adds and initialises a rig from an in-memory asset with the given store (memory when null).</summary>
        public static InputRig BuildRuntime(GameObject root, InputActionAsset asset, IBindingStore store)
        {
            root.SetActive(false); // Awake must not run before Initialize sets the asset
            InputRig rig = root.AddComponent<InputRig>();
            rig.Initialize(asset, store ?? new MemoryBindingStore());
            root.SetActive(true);
            return rig;
        }
    }
}
