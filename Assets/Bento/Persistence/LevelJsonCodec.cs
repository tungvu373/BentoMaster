using System;
using System.Collections.Generic;
using Bento.Core.Math;
using Bento.Core.Model;
using Newtonsoft.Json;

namespace Bento.Persistence
{
    public sealed class LevelJsonDto
    {
        [JsonProperty("schemaVersion")] public int SchemaVersion { get; set; } = 1;
        [JsonProperty("levelId")] public string LevelId { get; set; }
        [JsonProperty("chapterId")] public string ChapterId { get; set; }
        [JsonProperty("orderInChapter")] public int OrderInChapter { get; set; }
        [JsonProperty("title")] public string Title { get; set; }
        [JsonProperty("width")] public int Width { get; set; }
        [JsonProperty("height")] public int Height { get; set; }
        [JsonProperty("blockedCells")] public List<int[]> BlockedCells { get; set; } = new List<int[]>();
        [JsonProperty("isTutorial")] public bool IsTutorial { get; set; }
        [JsonProperty("tutorialHintText")] public string TutorialHintText { get; set; } = "";
        [JsonProperty("seed")] public ulong Seed { get; set; }
        [JsonProperty("difficultyScore")] public int DifficultyScore { get; set; }
        [JsonProperty("solutionCountCapped")] public int SolutionCountCapped { get; set; } = 1;
        [JsonProperty("pieces")] public List<PieceJsonDto> Pieces { get; set; } = new List<PieceJsonDto>();
        [JsonProperty("witness")] public List<WitnessPlacementJsonDto> Witness { get; set; } = new List<WitnessPlacementJsonDto>();
    }

    public sealed class PieceJsonDto
    {
        [JsonProperty("pieceId")] public int PieceId { get; set; }
        [JsonProperty("skin")] public string Skin { get; set; } = "Rice";
        [JsonProperty("initialTrayRotation")] public int InitialTrayRotation { get; set; }
        [JsonProperty("isLocked")] public bool IsLocked { get; set; }
        [JsonProperty("cells")] public List<int[]> Cells { get; set; } = new List<int[]>();
    }

    public sealed class WitnessPlacementJsonDto
    {
        [JsonProperty("pieceId")] public int PieceId { get; set; }
        [JsonProperty("origin")] public int[] Origin { get; set; }
        [JsonProperty("rotation")] public int Rotation { get; set; }
    }

    public static class LevelJsonCodec
    {
        public static LevelData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("Level JSON cannot be empty.", nameof(json));

            var dto = JsonConvert.DeserializeObject<LevelJsonDto>(json);
            if (dto == null)
                throw new InvalidOperationException("Failed to parse LevelJsonDto.");

            ulong blockedMask = 0UL;
            if (dto.BlockedCells != null)
            {
                for (int i = 0; i < dto.BlockedCells.Count; i++)
                {
                    var pair = dto.BlockedCells[i];
                    if (pair != null && pair.Length >= 2)
                    {
                        int bx = pair[0], by = pair[1];
                        if (bx >= 0 && bx < dto.Width && by >= 0 && by < dto.Height)
                            blockedMask |= BitMath.BitAt(bx, by, dto.Width);
                    }
                }
            }

            var pieces = new List<PieceDefinition>(dto.Pieces != null ? dto.Pieces.Count : 0);
            var pieceById = new Dictionary<int, PieceDefinition>();

            if (dto.Pieces != null)
            {
                for (int i = 0; i < dto.Pieces.Count; i++)
                {
                    var pDto = dto.Pieces[i];
                    var cells = new List<Int2>(pDto.Cells != null ? pDto.Cells.Count : 0);
                    if (pDto.Cells != null)
                    {
                        for (int c = 0; c < pDto.Cells.Count; c++)
                        {
                            var xy = pDto.Cells[c];
                            if (xy != null && xy.Length >= 2)
                                cells.Add(new Int2(xy[0], xy[1]));
                        }
                    }

                    if (!Enum.TryParse<FoodSkinId>(pDto.Skin, ignoreCase: true, out var skin))
                        skin = (FoodSkinId)(i % 8);

                    var def = new PieceDefinition(pDto.PieceId, new Polyomino(cells), skin, pDto.InitialTrayRotation, pDto.IsLocked);
                    pieces.Add(def);
                    pieceById[def.PieceId] = def;
                }
            }

            var witnessPlacements = new List<PiecePlacement>(dto.Witness != null ? dto.Witness.Count : 0);
            if (dto.Witness != null)
            {
                for (int i = 0; i < dto.Witness.Count; i++)
                {
                    var wDto = dto.Witness[i];
                    var origin = (wDto.Origin != null && wDto.Origin.Length >= 2)
                        ? new Int2(wDto.Origin[0], wDto.Origin[1])
                        : Int2.Zero;
                    ulong mask = 0UL;
                    if (pieceById.TryGetValue(wDto.PieceId, out var def))
                        def.Shape.TryBuildBoardMask(wDto.Rotation, origin, dto.Width, dto.Height, out mask);

                    witnessPlacements.Add(new PiecePlacement(wDto.PieceId, origin, wDto.Rotation, mask));
                }
            }

            return new LevelData(
                dto.LevelId,
                dto.ChapterId,
                dto.OrderInChapter,
                dto.Title,
                dto.Width,
                dto.Height,
                blockedMask,
                pieces,
                new LevelWitness(witnessPlacements),
                dto.Seed,
                dto.IsTutorial,
                dto.TutorialHintText,
                dto.DifficultyScore,
                dto.SolutionCountCapped);
        }

        public static string ToJson(LevelData level, bool indented = true)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));

            var blockedCells = new List<int[]>();
            ulong bScan = level.BlockedMask;
            while (bScan != 0UL)
            {
                int idx = BitMath.TrailingZeroCount(bScan);
                bScan &= bScan - 1UL;
                var p = BitMath.IndexToInt2(idx, level.Width);
                blockedCells.Add(new[] { p.X, p.Y });
            }

            var pieceDtos = new List<PieceJsonDto>(level.Pieces.Count);
            for (int i = 0; i < level.Pieces.Count; i++)
            {
                var p = level.Pieces[i];
                var baseCells = p.Shape.BaseRotation.Cells;
                var cellList = new List<int[]>(baseCells.Count);
                for (int c = 0; c < baseCells.Count; c++)
                    cellList.Add(new[] { baseCells[c].X, baseCells[c].Y });

                pieceDtos.Add(new PieceJsonDto
                {
                    PieceId = p.PieceId,
                    Skin = p.Skin.ToString(),
                    InitialTrayRotation = p.InitialTrayRotation,
                    IsLocked = p.IsLocked,
                    Cells = cellList
                });
            }

            var witnessDtos = new List<WitnessPlacementJsonDto>();
            if (level.Witness != null)
            {
                for (int i = 0; i < level.Witness.Placements.Count; i++)
                {
                    var wp = level.Witness.Placements[i];
                    witnessDtos.Add(new WitnessPlacementJsonDto
                    {
                        PieceId = wp.PieceId,
                        Origin = new[] { wp.Origin.X, wp.Origin.Y },
                        Rotation = wp.Rotation
                    });
                }
            }

            var dto = new LevelJsonDto
            {
                SchemaVersion = 1,
                LevelId = level.LevelId,
                ChapterId = level.ChapterId,
                OrderInChapter = level.OrderInChapter,
                Title = level.Title,
                Width = level.Width,
                Height = level.Height,
                BlockedCells = blockedCells,
                IsTutorial = level.IsTutorial,
                TutorialHintText = level.TutorialHintText,
                Seed = level.Seed,
                DifficultyScore = level.DifficultyScore,
                SolutionCountCapped = level.SolutionCountCapped,
                Pieces = pieceDtos,
                Witness = witnessDtos
            };

            return JsonConvert.SerializeObject(dto, indented ? Formatting.Indented : Formatting.None);
        }
    }
}
