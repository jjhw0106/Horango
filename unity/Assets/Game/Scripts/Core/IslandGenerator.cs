using System;

namespace Horango.Core
{
    /// <summary>
    /// 시드 하나로 섬 전체(칸 지도·나무·바위·짐승 자리)를 만든다. 같은 시드면 항상 같은 섬.
    /// </summary>
    public static class IslandGenerator
    {
        public const int DefaultSeed = 20261201;

        public static Island Generate(int seed = DefaultSeed, int size = 112)
        {
            var field = new IslandField(seed, size);
            var island = new Island { Field = field, Map = new WorldMap(field) };
            var map = island.Map;
            int nextId = 1;

            // 1) 나무·바위·덤불 — 칸마다 지역별 확률로 굴려 놓는다. 가까이 붙지 않게 주변 칸을 본다.
            for (int z = 0; z < map.Height; z++)
            for (int x = 0; x < map.Width; x++)
            {
                if (!map.IsFree(x, z)) continue;
                var g = map.GroundAt(x, z);
                if (g == Ground.Sand || g == Ground.Dirt) continue;
                float cx = x + 0.5f, cz = z + 0.5f;
                if (Vec2.Distance(new Vec2(cx, cz), field.Camp) < IslandField.CampRadius + 3) continue;
                var s = field.Sample(cx, cz);
                if (s.Path > 0.2f || s.Pond > 0.02f) continue;

                float roll = Noise.Hash01(x, z, seed + 100);
                string kind = null;
                float treeP = g switch
                {
                    Ground.Forest => 0.13f + s.Forest * 0.07f,
                    Ground.Grass => 0.018f,
                    Ground.Rock => 0.025f,
                    Ground.Ash => 0.045f,
                    _ => 0,
                };
                float rockP = g switch
                {
                    Ground.Rock => 0.085f,
                    Ground.Ash => 0.03f,
                    Ground.Grass => 0.006f,
                    Ground.Forest => 0.008f,
                    _ => 0,
                };
                float bushP = g switch
                {
                    Ground.Grass => 0.01f,
                    Ground.Forest => 0.02f,
                    _ => 0,
                };
                int spacing;
                if (roll < treeP)
                {
                    kind = g switch
                    {
                        Ground.Ash => "tree_dead",
                        Ground.Rock => "tree_pine",
                        Ground.Forest => Pick(x, z, seed + 101, "tree_common", "tree_pine", "tree_twisted", "tree_common"),
                        _ => "tree_common",
                    };
                    spacing = 2;
                }
                else if (roll < treeP + rockP) { kind = g == Ground.Ash ? "rock_dark" : "rock"; spacing = 1; }
                else if (roll < treeP + rockP + bushP) { kind = "bush"; spacing = 1; }
                else continue;

                if (HasNeighbor(map, x, z, spacing)) continue;
                float jx = (Noise.Hash01(x, z, seed + 102) - 0.5f) * 0.35f;
                float jz = (Noise.Hash01(x, z, seed + 103) - 0.5f) * 0.35f;
                var node = new NodeSpawn
                {
                    Id = nextId++,
                    Kind = kind,
                    Variant = (int)(Noise.Hash01(x, z, seed + 104) * 5),
                    CellX = x,
                    CellZ = z,
                    X = cx + jx,
                    Z = cz + jz,
                    Yaw = Noise.Hash01(x, z, seed + 105) * 360f,
                    Scale = 0.85f + Noise.Hash01(x, z, seed + 106) * 0.3f,
                };
                island.Nodes.Add(node);
                map.Occupy(x, z, node.Id);
            }

            // 2) 짐승 무리 — 지역마다 정해진 종
            AddHerd(island, "Parasaurolophus", field.Camp + new Vec2(14, 10), 3, 6f, seed + 201);
            AddHerd(island, "Apatosaurus", field.Pond + new Vec2(8, 6), 1, 5f, seed + 202);
            AddHerd(island, "Velociraptor", field.Forest + new Vec2(2, 2), 3, 5f, seed + 203);
            AddHerd(island, "Stegosaurus", field.Rocks + new Vec2(-3, 6), 2, 5f, seed + 204);
            AddHerd(island, "Triceratops", field.Rocks + new Vec2(2, -6), 2, 5f, seed + 205);
            AddHerd(island, "Trex", field.Badlands, 1, 4f, seed + 206);
            // 정예·우두머리 (C2 변종) — 목록 끝에 붙여야 저장된 공룡 번호가 안 밀림
            AddHerd(island, "AlphaRaptor", field.Forest + new Vec2(4, 0), 1, 4f, seed + 207);
            AddHerd(island, "VolcanicTrike", field.Rocks + new Vec2(7, 1), 1, 4f, seed + 208);
            AddHerd(island, "TyrantKing", field.Badlands + new Vec2(0, 8), 1, 4f, seed + 209);

            island.PlayerSpawn = field.Camp + new Vec2(1.8f, -1.6f);
            return island;
        }

        static void AddHerd(Island island, string species, Vec2 at, int count, float radius, int salt)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Noise.Hash01(i, 0, salt) * (float)Math.PI * 2;
                float r = count == 1 ? 0 : 1.5f + Noise.Hash01(i, 1, salt) * 2.5f;
                var p = at + new Vec2((float)Math.Cos(a) * r, (float)Math.Sin(a) * r);
                var (fx, fz) = island.Map.NearestFree((int)Math.Floor(p.X), (int)Math.Floor(p.Z));
                island.Creatures.Add(new CreatureSpawn { Species = species, X = fx + 0.5f, Z = fz + 0.5f, HomeRadius = radius });
            }
        }

        static bool HasNeighbor(WorldMap map, int x, int z, int r)
        {
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
                if ((dx != 0 || dz != 0) && map.OccupantAt(x + dx, z + dz) != 0) return true;
            return false;
        }

        static string Pick(int x, int z, int salt, params string[] options) =>
            options[Math.Min(options.Length - 1, (int)(Noise.Hash01(x, z, salt) * options.Length))];
    }
}
