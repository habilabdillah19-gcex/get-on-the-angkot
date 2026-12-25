namespace Angkot3D
{
    /// <summary>World metres to a map drawing, both ways. The player marker uses the same call as the roads.</summary>
    public readonly struct MapProjection
    {
        readonly Pt center;
        readonly float scale, width, height;

        /// <param name="scale">Drawing units per metre.</param>
        public MapProjection(Pt center, float scale, float width, float height)
        {
            this.center = center;
            this.scale = scale;
            this.width = width;
            this.height = height;
        }

        /// <summary>Drawing position from the lower left corner.</summary>
        public Pt ToMap(float x, float z) { return new Pt(width / 2f + (x - center.x) * scale, height / 2f + (z - center.z) * scale); }
        public Pt ToWorld(Pt map) { return new Pt(center.x + (map.x - width / 2f) / scale, center.z + (map.z - height / 2f) / scale); }
    }
}
