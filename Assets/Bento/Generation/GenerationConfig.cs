namespace Bento.Generation
{
    public sealed class GenerationConfig
    {
        public string LevelId { get; set; } = "GEN_01";
        public string ChapterId { get; set; } = "ch1_hinoki";
        public int OrderInChapter { get; set; } = 1;
        public string Title { get; set; } = "Generated Bento";
        public int Width { get; set; } = 4;
        public int Height { get; set; } = 4;
        public ulong BlockedMask { get; set; } = 0UL;
        public int MinPieceSize { get; set; } = 3;
        public int MaxPieceSize { get; set; } = 5;
        public int MaxAttempts { get; set; } = 250;
        public int MaxIdenticalShapes { get; set; } = 2;
        public bool RandomizeBaseOrientations { get; set; } = true;
        public bool RandomizeTrayRotations { get; set; } = true;
    }
}
