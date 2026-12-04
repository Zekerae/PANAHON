using System;
using System.Collections.Generic;
using UnityEngine;

namespace Panahon.Data
{
    public enum WebTileType
    {
        Start,
        Clue,
        Event,
        Danger,
        Artifact,
        TimeGate,
        Paradox,
        Empty
    }

    [Serializable]
    public struct WebTilePoint
    {
        public float XPercent;
        public float YPercent;
        public WebTileType TileType;

        public WebTilePoint(float xPercent, float yPercent, WebTileType tileType)
        {
            XPercent = xPercent;
            YPercent = yPercent;
            TileType = tileType;
        }
    }

    /// <summary>
    /// Exact 1:1 port of ERA_TILE_COORDINATES and ERA_TILE_LAYOUTS from PANAHON-Web-Based (gameData.js).
    /// Coordinates are percentages (0..100) from top-left of Full Map.png (1024x765).
    /// </summary>
    public static class WebMapLayoutCatalog
    {
        public static readonly Vector2 CentralNexusPercent = new Vector2(50f, 49f);

        private static Dictionary<EraType, WebTilePoint[]> cachedLayouts;

        public static IReadOnlyDictionary<EraType, WebTilePoint[]> EraTiles
        {
            get
            {
                if (cachedLayouts == null)
                {
                    cachedLayouts = BuildLayouts();
                }
                return cachedLayouts;
            }
        }

        public static WebTilePoint[] GetEraTiles(EraType era)
        {
            return EraTiles.TryGetValue(era, out var list) ? list : Array.Empty<WebTilePoint>();
        }

        public static Color GetTileDiscColor(WebTileType type)
        {
            switch (type)
            {
                case WebTileType.Start:    return new Color(0.06f, 0.72f, 0.35f, 1f);
                case WebTileType.Clue:     return new Color(0.12f, 0.52f, 0.96f, 1f);
                case WebTileType.Event:    return new Color(0.95f, 0.77f, 0.06f, 1f);
                case WebTileType.Danger:   return new Color(0.90f, 0.25f, 0.22f, 1f);
                case WebTileType.Artifact: return new Color(0.61f, 0.35f, 0.71f, 1f);
                case WebTileType.TimeGate: return new Color(0.00f, 0.85f, 0.95f, 1f);
                case WebTileType.Paradox:  return new Color(0.75f, 0.15f, 0.20f, 1f);
                default:                   return new Color(0.32f, 0.38f, 0.45f, 1f);
            }
        }

        public static Color GetTileBorderColor(WebTileType type)
        {
            switch (type)
            {
                case WebTileType.Artifact: return new Color(1.00f, 0.84f, 0.00f, 1f);
                case WebTileType.TimeGate: return new Color(0.88f, 1.00f, 1.00f, 1f);
                case WebTileType.Paradox:  return new Color(1.00f, 0.60f, 0.67f, 1f);
                default:                   return new Color(1.00f, 1.00f, 1.00f, 0.85f);
            }
        }

        public static string GetTileSymbol(WebTileType type)
        {
            switch (type)
            {
                case WebTileType.Start:    return "S";
                case WebTileType.Clue:     return "?";
                case WebTileType.Event:    return "*";
                case WebTileType.Danger:   return "!";
                case WebTileType.Artifact: return "A";
                case WebTileType.TimeGate: return "G";
                case WebTileType.Paradox:  return "P";
                default:                   return "•";
            }
        }

        private static Dictionary<EraType, WebTilePoint[]> BuildLayouts()
        {
            return new Dictionary<EraType, WebTilePoint[]>
            {
                {
                    EraType.SpanishEra,
                    new[]
                    {
                        new WebTilePoint(45.9f, 17.6f, WebTileType.Start),
                        new WebTilePoint(44.7f, 22.5f, WebTileType.Event),
                        new WebTilePoint(42.9f, 26.9f, WebTileType.Empty),
                        new WebTilePoint(41.0f, 31.4f, WebTileType.Danger),
                        new WebTilePoint(43.5f, 34.4f, WebTileType.Empty),
                        new WebTilePoint(45.4f, 38.6f, WebTileType.TimeGate),
                        new WebTilePoint(37.6f, 29.5f, WebTileType.Clue),
                        new WebTilePoint(35.7f, 24.7f, WebTileType.Event),
                        new WebTilePoint(34.1f, 20.0f, WebTileType.Empty),
                        new WebTilePoint(32.0f, 15.9f, WebTileType.Event),
                        new WebTilePoint(28.6f, 14.1f, WebTileType.Clue),
                        new WebTilePoint(25.1f, 13.5f, WebTileType.Paradox),
                        new WebTilePoint(21.7f, 12.9f, WebTileType.Event),
                        new WebTilePoint(18.4f, 14.5f, WebTileType.Empty),
                        new WebTilePoint(17.3f, 18.6f, WebTileType.Danger),
                        new WebTilePoint(13.9f, 19.2f, WebTileType.Paradox),
                        new WebTilePoint(10.5f, 19.2f, WebTileType.Clue),
                        new WebTilePoint( 6.8f, 18.6f, WebTileType.Event),
                        new WebTilePoint( 4.2f, 21.8f, WebTileType.Empty),
                        new WebTilePoint( 3.6f, 26.5f, WebTileType.Paradox),
                        new WebTilePoint( 5.0f, 31.6f, WebTileType.Event),
                        new WebTilePoint( 8.7f, 35.2f, WebTileType.Paradox),
                        new WebTilePoint(13.4f, 35.4f, WebTileType.Clue),
                        new WebTilePoint(17.1f, 32.3f, WebTileType.Danger),
                        new WebTilePoint(17.8f, 25.1f, WebTileType.Artifact)
                    }
                },
                {
                    EraType.AmericanEra,
                    new[]
                    {
                        new WebTilePoint(93.3f, 24.6f, WebTileType.Start),
                        new WebTilePoint(92.5f, 29.5f, WebTileType.Empty),
                        new WebTilePoint(91.5f, 34.0f, WebTileType.Clue),
                        new WebTilePoint(89.0f, 37.0f, WebTileType.Paradox),
                        new WebTilePoint(85.0f, 37.6f, WebTileType.Empty),
                        new WebTilePoint(82.0f, 35.8f, WebTileType.Event),
                        new WebTilePoint(78.5f, 33.6f, WebTileType.Empty),
                        new WebTilePoint(75.0f, 34.2f, WebTileType.Event),
                        new WebTilePoint(71.5f, 34.8f, WebTileType.Danger),
                        new WebTilePoint(67.5f, 35.5f, WebTileType.Event),
                        new WebTilePoint(63.5f, 35.5f, WebTileType.Empty),
                        new WebTilePoint(59.8f, 34.5f, WebTileType.Danger),
                        new WebTilePoint(56.4f, 36.8f, WebTileType.Event),
                        new WebTilePoint(53.0f, 43.5f, WebTileType.TimeGate),
                        new WebTilePoint(56.8f, 27.5f, WebTileType.Clue),
                        new WebTilePoint(60.5f, 26.0f, WebTileType.Paradox),
                        new WebTilePoint(64.0f, 27.0f, WebTileType.Danger),
                        new WebTilePoint(65.5f, 24.5f, WebTileType.Empty),
                        new WebTilePoint(69.5f, 22.0f, WebTileType.Clue),
                        new WebTilePoint(74.0f, 20.0f, WebTileType.Paradox),
                        new WebTilePoint(78.5f, 20.5f, WebTileType.Event),
                        new WebTilePoint(82.5f, 22.5f, WebTileType.Danger),
                        new WebTilePoint(83.5f, 26.5f, WebTileType.Artifact),
                        new WebTilePoint(82.5f, 31.8f, WebTileType.Danger)
                    }
                },
                {
                    EraType.JapaneseEra,
                    new[]
                    {
                        new WebTilePoint( 7.7f, 88.0f, WebTileType.Start),
                        new WebTilePoint( 7.2f, 94.2f, WebTileType.Empty),
                        new WebTilePoint(13.5f, 91.5f, WebTileType.Danger),
                        new WebTilePoint(16.8f, 84.7f, WebTileType.Clue),
                        new WebTilePoint(20.3f, 79.9f, WebTileType.Paradox),
                        new WebTilePoint(24.8f, 78.2f, WebTileType.Event),
                        new WebTilePoint(28.9f, 79.9f, WebTileType.Empty),
                        new WebTilePoint(32.2f, 86.3f, WebTileType.Event),
                        new WebTilePoint(35.4f, 92.3f, WebTileType.Paradox),
                        new WebTilePoint(39.6f, 93.7f, WebTileType.Clue),
                        new WebTilePoint(43.6f, 91.6f, WebTileType.Event),
                        new WebTilePoint(45.9f, 86.0f, WebTileType.Empty),
                        new WebTilePoint(45.6f, 78.4f, WebTileType.Danger),
                        new WebTilePoint(43.5f, 72.5f, WebTileType.Artifact),
                        new WebTilePoint(42.4f, 66.4f, WebTileType.Danger),
                        new WebTilePoint(44.6f, 60.5f, WebTileType.TimeGate),
                        new WebTilePoint(38.7f, 59.6f, WebTileType.Event),
                        new WebTilePoint(32.7f, 60.5f, WebTileType.Paradox),
                        new WebTilePoint(27.8f, 63.1f, WebTileType.Clue),
                        new WebTilePoint(22.4f, 61.8f, WebTileType.Danger),
                        new WebTilePoint(17.4f, 60.1f, WebTileType.Empty),
                        new WebTilePoint(11.1f, 59.9f, WebTileType.Event),
                        new WebTilePoint( 8.4f, 63.5f, WebTileType.Paradox),
                        new WebTilePoint( 7.6f, 70.7f, WebTileType.Clue),
                        new WebTilePoint( 7.7f, 76.9f, WebTileType.Empty),
                        new WebTilePoint( 7.3f, 83.5f, WebTileType.Event)
                    }
                },
                {
                    EraType.MythLegendEra,
                    new[]
                    {
                        new WebTilePoint(89.6f, 37.3f, WebTileType.Start),
                        new WebTilePoint(89.1f, 46.5f, WebTileType.Clue),
                        new WebTilePoint(90.3f, 54.0f, WebTileType.Paradox),
                        new WebTilePoint(89.4f, 85.0f, WebTileType.Event),
                        new WebTilePoint(85.7f, 87.8f, WebTileType.Danger),
                        new WebTilePoint(81.5f, 87.6f, WebTileType.Artifact),
                        new WebTilePoint(78.0f, 83.9f, WebTileType.Danger),
                        new WebTilePoint(74.8f, 80.8f, WebTileType.Event),
                        new WebTilePoint(68.2f, 86.9f, WebTileType.Paradox),
                        new WebTilePoint(65.6f, 92.5f, WebTileType.Clue),
                        new WebTilePoint(61.2f, 93.9f, WebTileType.Danger),
                        new WebTilePoint(57.0f, 91.2f, WebTileType.Empty),
                        new WebTilePoint(53.8f, 85.5f, WebTileType.Event),
                        new WebTilePoint(51.2f, 77.6f, WebTileType.Danger),
                        new WebTilePoint(53.0f, 70.0f, WebTileType.Empty),
                        new WebTilePoint(57.4f, 62.5f, WebTileType.Event),
                        new WebTilePoint(58.1f, 56.5f, WebTileType.Empty),
                        new WebTilePoint(56.6f, 50.8f, WebTileType.TimeGate),
                        new WebTilePoint(59.5f, 46.5f, WebTileType.Event),
                        new WebTilePoint(63.7f, 46.5f, WebTileType.Event),
                        new WebTilePoint(68.4f, 45.8f, WebTileType.Clue),
                        new WebTilePoint(71.8f, 52.0f, WebTileType.Paradox),
                        new WebTilePoint(73.9f, 58.2f, WebTileType.Paradox),
                        new WebTilePoint(74.4f, 66.5f, WebTileType.Clue)
                    }
                }
            };
        }
    }
}
