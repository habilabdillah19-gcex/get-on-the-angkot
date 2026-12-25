using System;
using UnityEngine;

namespace Angkot3D
{
    /// <summary>
    /// Moves a node of an imported model around axes of the whole model. Imported nodes keep Blender's own
    /// axes, so every turn is expressed in model space (X right, Y up, Z forward) relative to the rest pose.
    /// </summary>
    public sealed class Part
    {
        public readonly Transform Node;
        public readonly Vector3 RestPosition;
        readonly Transform model;
        readonly Quaternion restRotation;

        public Part(Transform model, string name)
        {
            this.model = model;
            Node = Find(model, name);
            RestPosition = model.InverseTransformPoint(Node.position);
            restRotation = Quaternion.Inverse(model.rotation) * Node.rotation;
        }

        public void Turn(Quaternion turn, Vector3 move = default(Vector3))
        {
            Node.SetPositionAndRotation(model.TransformPoint(RestPosition + move), model.rotation * turn * restRotation);
        }

        public static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            throw new InvalidOperationException("'" + name + "' not found in " + root.name);
        }

        /// <summary>Unity adds the mesh name in front of shape names of some files, so the end is compared.</summary>
        public static bool HasShape(SkinnedMeshRenderer skin, string name)
        {
            for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                if (skin.sharedMesh.GetBlendShapeName(i).EndsWith(name, StringComparison.Ordinal)) return true;
            return false;
        }

        public static int Shape(SkinnedMeshRenderer skin, string name)
        {
            for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                if (skin.sharedMesh.GetBlendShapeName(i).EndsWith(name, StringComparison.Ordinal)) return i;
            throw new InvalidOperationException("Shape '" + name + "' not found in " + skin.name);
        }
    }
}
