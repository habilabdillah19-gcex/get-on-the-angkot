using Godot;

namespace Angkot3D
{
    /// <summary>
    /// Waits until the graphics chip has everything it needs to draw the street. Without this the first pictures of the
    /// first trip showed the cockpit in front of an empty sky.
    /// </summary>
    sealed class WarmUp
    {
        const int Quiet = 6;
        const float Longest = 8f;
        static readonly RenderingServer.RenderingInfo[] Counters =
        {
            RenderingServer.RenderingInfo.PipelineCompilationsMesh, RenderingServer.RenderingInfo.PipelineCompilationsSurface,
            RenderingServer.RenderingInfo.PipelineCompilationsDraw, RenderingServer.RenderingInfo.PipelineCompilationsSpecialization
        };

        ulong last;
        int quiet;
        float waited;

        public bool Done { private set; get; }

        /// <summary>Once per picture, until nothing new was compiled for some pictures or the longest wait is over.</summary>
        public void Step(float dt)
        {
            ulong now = 0;
            foreach (RenderingServer.RenderingInfo counter in Counters) now += RenderingServer.GetRenderingInfo(counter);
            quiet = now == last ? quiet + 1 : 0;
            last = now;
            waited += dt;
            Done = quiet >= Quiet || waited > Longest;
        }
    }
}
