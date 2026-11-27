using System.Globalization;
using UnityEngine;

namespace MosslightFrontier
{
    public enum MapMarkerKind { Village, Gate, Hamlet, Camp, Station }

    /// <summary>A place shown on the minimap and the full world map. Positions are world X / Z.</summary>
    public sealed class MapMarker
    {
        public string id;
        public MapMarkerKind kind;
        public string label;
        public Vector2 position;

        public string Serialize()
        {
            return (int)kind + "|" +
                   position.x.ToString("0.0", CultureInfo.InvariantCulture) + "|" +
                   position.y.ToString("0.0", CultureInfo.InvariantCulture) + "|" +
                   id + "|" + label;
        }

        public static MapMarker Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string[] parts = text.Split(new[] { '|' }, 5);
            if (parts.Length < 5) return null;
            int kindValue;
            float x, z;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out kindValue)) return null;
            if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out x)) return null;
            if (!float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z)) return null;
            if (kindValue < 0 || kindValue > (int)MapMarkerKind.Station) return null;
            return new MapMarker { kind = (MapMarkerKind)kindValue, position = new Vector2(x, z), id = parts[3], label = parts[4] };
        }
    }

    public static class MapUtil
    {
        private static readonly string[] CompassNames = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        /// <summary>Compass direction from one world X/Z point to another (+Z is north, +X is east).</summary>
        public static string Compass(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            if (d.sqrMagnitude < 1f) return "HERE";
            float angle = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            return CompassNames[Mathf.RoundToInt(angle / 45f) % 8];
        }

        public static Color KindColor(MapMarkerKind kind)
        {
            switch (kind)
            {
                case MapMarkerKind.Village: return new Color(0.95f, 0.76f, 0.38f);
                case MapMarkerKind.Gate: return new Color(0.3f, 0.9f, 0.8f);
                case MapMarkerKind.Hamlet: return new Color(0.88f, 0.84f, 0.7f);
                case MapMarkerKind.Camp: return new Color(0.93f, 0.5f, 0.3f);
                default: return new Color(0.5f, 0.7f, 0.95f);
            }
        }

        public static string KindName(MapMarkerKind kind)
        {
            switch (kind)
            {
                case MapMarkerKind.Village: return "Village";
                case MapMarkerKind.Gate: return "Gate";
                case MapMarkerKind.Hamlet: return "Hamlet";
                case MapMarkerKind.Camp: return "Camp";
                default: return "Your station";
            }
        }
    }
}
