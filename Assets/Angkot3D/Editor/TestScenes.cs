using UnityEngine.TestTools;

namespace Angkot3D.Editor
{
    /// <summary>Makes sure the scene exists before Play Mode tests load it.</summary>
    public sealed class TestScenes : IPrebuildSetup
    {
        public void Setup() { ProjectBuilder.EnsureScene(); }
    }
}
