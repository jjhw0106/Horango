using System;

namespace Horango.Core
{
    /// <summary>
    /// 시드 하나로 섬 전체(칸 지도·나무·바위·짐승 자리)를 만든다. 같은 시드면 항상 같은 섬.
    /// </summary>
    public static class IslandGenerator
    {
        public const int DefaultSeed = 20261201;

        /// <summary>데이터의 지역 규칙으로 (없으면 마을).</summary>
        public static Island Generate(GameData data, string regionId = GameData.VillageId, int? seed = null)
        {
            var r = data.Region(regionId) ?? data.Village;
            return seed.HasValue ? Generate(seed.Value, r.Size, r) : Generate(r);
        }

        public static Island Generate(RegionDef region) => Generate(region.Seed, region.Size, region);

        public static Island Generate(int seed = DefaultSeed, int size = 112, RegionDef region = null)
        {
            region ??= RegionDef.Fallback;
            var field = new IslandField(seed, size, region);
            var island = new Island { Field = field, Map = new WorldMap(field), Region = region, Dungeon = field.Layout };
            if (field.Layout != null) return FillDungeon(island, seed);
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
                else if (roll < treeP + rockP)
                {
                    bool dark = g == Ground.Ash || (g == Ground.Rock && Noise.Hash01(x, z, seed + 107) < region.DarkRock);
                    kind = dark ? "rock_dark" : "rock";
                    spacing = 1;
                }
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

            // 2) 짐승 무리 — 지역 표대로 (데이터 없이 만든 마을은 예전 표)
            var herds = region.Herds.Count > 0 ? region.Herds : LegacyHerds;
            for (int i = 0; i < herds.Count; i++)
            {
                var h = herds[i];
                AddHerd(island, h.Species, field.Anchor(h.At) + new Vec2(h.Dx, h.Dz), h.Count, h.R, seed + 201 + i);
            }

            island.PlayerSpawn = field.Camp + new Vec2(1.8f, -1.6f);
            return island;
        }

        /// <summary>지역 표가 없을 때(데이터 없이 만든 섬) — M8 전 한 섬 시절 무리.</summary>
        static readonly System.Collections.Generic.List<HerdDef> LegacyHerds = new System.Collections.Generic.List<HerdDef>
        {
            new HerdDef { Species = "Parasaurolophus", At = "Camp", Dx = 14, Dz = 10, Count = 3, R = 6 },
            new HerdDef { Species = "Apatosaurus", At = "Pond", Dx = 8, Dz = 6, Count = 1, R = 5 },
            new HerdDef { Species = "Velociraptor", At = "Forest", Dx = 2, Dz = 2, Count = 3, R = 5 },
            new HerdDef { Species = "Stegosaurus", At = "Rocks", Dx = -3, Dz = 6, Count = 2, R = 5 },
            new HerdDef { Species = "Triceratops", At = "Rocks", Dx = 2, Dz = -6, Count = 2, R = 5 },
            new HerdDef { Species = "Trex", At = "Badlands", Count = 1, R = 4 },
            new HerdDef { Species = "AlphaRaptor", At = "Forest", Dx = 4, Count = 1, R = 4 },
            new HerdDef { Species = "VolcanicTrike", At = "Rocks", Dx = 7, Dz = 1, Count = 1, R = 4 },
            new HerdDef { Species = "TyrantKing", At = "Badlands", Dz = 8, Count = 1, R = 4 },
        };

        /// <summary>던전: 전투방마다 적 무리(뒤 방일수록 많고 정예가 섞임), 보스방에 보스. 캘 것은 없음.</summary>
        static Island FillDungeon(Island island, int seed)
        {
            var region = island.Region;
            var rng = new Random(seed + 77);
            foreach (var room in island.Dungeon.Rooms)
            {
                if (room.Kind == RoomKind.Battle && region.Pool.Count > 0)
                {
                    int count = Math.Min(5, 2 + room.Index / 2 + rng.Next(2));
                    for (int i = 0; i < count; i++)
                    {
                        string sp = region.Pool.Count > 1 && room.Index >= 2 && i == 0 ? region.Pool[1] : region.Pool[0];
                        AddInRoom(island, sp, room, rng);
                    }
                }
                else if (room.Kind == RoomKind.Boss && region.Boss != null)
                {
                    var (fx, fz) = island.Map.NearestFree((int)room.Center.X + 2, (int)room.Center.Z);
                    island.Creatures.Add(new CreatureSpawn { Species = region.Boss, X = fx + 0.5f, Z = fz + 0.5f, HomeRadius = room.HalfW, Room = room.Index });
                }
            }
            island.PlayerSpawn = island.Dungeon.Rooms[0].Center + new Vec2(-2f, 0);
            return island;
        }

        static void AddInRoom(Island island, string species, DungeonRoom room, Random rng)
        {
            var p = room.Center + new Vec2((float)(rng.NextDouble() * 2 - 1) * (room.HalfW - 1.5f), (float)(rng.NextDouble() * 2 - 1) * (room.HalfH - 1.5f));
            var (fx, fz) = island.Map.NearestFree((int)Math.Floor(p.X), (int)Math.Floor(p.Z));
            island.Creatures.Add(new CreatureSpawn { Species = species, X = fx + 0.5f, Z = fz + 0.5f, HomeRadius = Math.Min(room.HalfW, room.HalfH), Room = room.Index });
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
