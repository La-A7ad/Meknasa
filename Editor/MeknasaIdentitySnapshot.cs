using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Sledge.Formats.Map.Objects;

namespace Scopa.Editor
{
    /// <summary>Describes an entity for identity matching without depending on map entity order.</summary>
    internal static class MeknasaIdentitySnapshot
    {
        internal static MeknasaIdentityMatcher.Entry Describe(Entity entity)
        {
            var result = new MeknasaIdentityMatcher.Entry { fingerprint = MeknasaMapIdentity.Fingerprint(entity), className = entity.ClassName };
            if (entity.Properties.TryGetValue("origin", out string origin))
            {
                string[] words = origin.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length == 3 && float.TryParse(words[0], NumberStyles.Float, CultureInfo.InvariantCulture, out result.x) &&
                    float.TryParse(words[1], NumberStyles.Float, CultureInfo.InvariantCulture, out result.y) &&
                    float.TryParse(words[2], NumberStyles.Float, CultureInfo.InvariantCulture, out result.z)) result.hasPosition = true;
                var properties = new List<string>();
                foreach (var property in entity.Properties)
                    if (property.Key != "origin" && property.Key != "targetname" && property.Key != "_meknasa_id" &&
                        !property.Key.StartsWith("_tb_", StringComparison.Ordinal)) properties.Add(property.Key + "=" + property.Value);
                properties.Sort(StringComparer.Ordinal);
                result.shape = "point:" + Hash(string.Join("\n", properties));
            }
            else
            {
                // Axis-aligned single-brush bounds let us recognise an unchanged box translated in any direction.
                Solid only = null;
                foreach (var child in entity.Children)
                    if (child is Solid solid) { if (only != null) { only = null; break; } only = solid; }
                if (only != null)
                {
                    float[] min = { float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity };
                    float[] max = { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
                    bool axisAligned = true;
                    foreach (var face in only.Faces)
                    {
                        var n = face.Plane.Normal;
                        int axis = Math.Abs(n.X) > 0.9999f ? 0 : Math.Abs(n.Y) > 0.9999f ? 1 : Math.Abs(n.Z) > 0.9999f ? 2 : -1;
                        if (axis < 0) { axisAligned = false; break; }
                        float component = axis == 0 ? n.X : axis == 1 ? n.Y : n.Z;
                        float location = face.Plane.D / component;
                        min[axis] = Math.Min(min[axis], location);
                        max[axis] = Math.Max(max[axis], location);
                    }
                    for (int i = 0; i < 3; i++) if (float.IsInfinity(min[i]) || min[i] == max[i]) axisAligned = false;
                    if (axisAligned)
                    {
                        result.hasPosition = true;
                        result.x = (min[0] + max[0]) * 0.5f;
                        result.y = (min[1] + max[1]) * 0.5f;
                        result.z = (min[2] + max[2]) * 0.5f;
                        result.shape = "box:" + F(max[0] - min[0]) + "," + F(max[1] - min[1]) + "," + F(max[2] - min[2]);
                    }
                }
            }
            if (!result.hasPosition && TryBrushAnchor(entity, out float x, out float y, out float z))
            {
                result.hasPosition = true;
                result.x = x; result.y = y; result.z = z;
            }
            result.label = entity.ClassName + (result.hasPosition ? " at (" + F(result.x) + ", " + F(result.y) + ", " + F(result.z) + ")" : " (position unavailable)");
            return result;
        }

        // Solve the least-squares intersection of brush planes. It gives a useful, deterministic
        // representative location even for sloped or multi-brush geometry, without claiming a pivot.
        private static bool TryBrushAnchor(Entity entity, out float x, out float y, out float z)
        {
            x = y = z = 0f;
            var matrix = new double[3, 4];
            int faces = 0;
            foreach (var child in entity.Children)
                if (child is Solid solid)
                    foreach (var face in solid.Faces)
                    {
                        var n = face.Plane.Normal;
                        double[] v = { n.X, n.Y, n.Z };
                        for (int row = 0; row < 3; row++)
                        {
                            for (int col = 0; col < 3; col++) matrix[row, col] += v[row] * v[col];
                            matrix[row, 3] += v[row] * face.Plane.D;
                        }
                        faces++;
                    }
            if (faces < 4) return false;
            for (int col = 0; col < 3; col++)
            {
                int pivot = col;
                for (int row = col + 1; row < 3; row++)
                    if (Math.Abs(matrix[row, col]) > Math.Abs(matrix[pivot, col])) pivot = row;
                if (Math.Abs(matrix[pivot, col]) < 1e-8) return false;
                if (pivot != col)
                    for (int k = col; k < 4; k++) { double swap = matrix[col, k]; matrix[col, k] = matrix[pivot, k]; matrix[pivot, k] = swap; }
                double divisor = matrix[col, col];
                for (int k = col; k < 4; k++) matrix[col, k] /= divisor;
                for (int row = 0; row < 3; row++)
                    if (row != col)
                    {
                        double factor = matrix[row, col];
                        for (int k = col; k < 4; k++) matrix[row, k] -= factor * matrix[col, k];
                    }
            }
            x = (float)matrix[0, 3]; y = (float)matrix[1, 3]; z = (float)matrix[2, 3];
            return !(float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z) || float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z));
        }

        private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);
        private static string Hash(string value)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value));
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }
    }
}
