using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using V = UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace Deadfall.World
{
    // Local -Z faces the player. Distances are metres from the socket or cell centre.
    public sealed partial class PassageKit
    {
        static readonly V X = V.right, Y = V.up, Z = V.forward;
        const int Dark = 0, Body = 1, Trim = 2, Paint = 3, Edge = 4, Black = 5, White = 6, Lit = 7, Marker = 8, Copper = 9, Status = 10, Backlight = 11;
        readonly List<V> vertices = new List<V>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int>[] tris = Enumerable.Range(0, Void + 1).Select(_ => new List<int>()).ToArray();
        // Each profile is extruded in a local plane. Positive depth projects towards the camera.
        void Face(int m, V a, V b, V c, V d)
        {
            int i = vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            var t = tris[m]; t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            V n = V.Cross(b - a, c - a);
            foreach (var p in new[] { a, b, c, d }) uv.Add(Abs(n.y) > Abs(n.x) && Abs(n.y) > Abs(n.z) ? new Vector2(p.x, p.z) : new Vector2(Abs(n.x) > Abs(n.z) ? p.z : p.x, p.y));
        }
        void Plate(int m, V p, V u, V v, float depth, float cut = 0)
        {
            V a = u * .5f, b = v * .5f, d = V.Cross(u, v).normalized * (depth * .5f);
            if (cut <= 0)
            {
                Face(m, p - a - b - d, p - a + b - d, p + a + b - d, p + a - b - d);
                Face(m, p - a - b + d, p + a - b + d, p + a + b + d, p - a + b + d);
                Face(m, p - a - b - d, p + a - b - d, p + a - b + d, p - a - b + d);
                Face(m, p - a + b - d, p - a + b + d, p + a + b + d, p + a + b - d);
                Face(m, p - a - b - d, p - a - b + d, p - a + b + d, p - a + b - d);
                Face(m, p + a - b - d, p + a + b - d, p + a + b + d, p + a - b + d);
                return;
            }
            V h = u.normalized * cut, k = v.normalized * cut;
            var ring = new[] { p - a - b + h, p + a - b - h, p + a - b + k, p + a + b - k, p + a + b - h, p - a + b + h, p - a + b - k, p - a - b + k };
            for (int i = 0; i < 8; i++)
            {
                V s = ring[i], e = ring[(i + 1) % 8];
                Face(m, s - d, e - d, e + d, s + d);
                if (i % 2 == 0)
                {
                    V f = ring[(i + 2) % 8];
                    Face(m, p - d, f - d, e - d, s - d); Face(m, p + d, s + d, e + d, f + d);
                }
            }
        }
        void Block(int m, float x, float y, float z, float w, float h, float depth, float cut = 0)
            => Plate(m, new V(x, y, z), X * w, Y * h, depth, cut);
        void Rod(int m, V p, V q, float radius, int sides = 10)
        {
            V a = (q - p).normalized, b = V.Cross(a, Abs(a.x) > .9 ? Y : X).normalized * radius, c = V.Cross(a, b);
            V prev = b;
            for (int i = 1; i <= sides; i++)
            {
                V next = b * Cos(i * 2 * PI / sides) + c * Sin(i * 2 * PI / sides);
                Face(m, p + prev, p + next, q + next, q + prev);
                if (i % 2 == 0)
                {
                    V before = b * Cos((i - 2) * 2 * PI / sides) + c * Sin((i - 2) * 2 * PI / sides);
                    Face(m, p, p + next, p + prev, p + before); Face(m, q, q + before, q + prev, q + next);
                }
                prev = next;
            }
        }
        void Bolt(float x, float y, float z, float r = .024f)
            => Rod(Edge, new V(x, y, z), new V(x, y, z - .022f), r, 6);
        void BuildPortal()
        {
            float top = med ? 3.53f : rail ? 3.76f : 3.64f;
            Block(Dark, 0, (top + 2.92f) / 2, -.424f, 3.12f, top - 2.92f, .186f, .08f);
            Block(Body, 0, top - .21f, -.54f, 3.04f, .49f, .11f, .078f);
            Block(Trim, 0, top + .052f, -.5f, 2.89f, .051f, .103f);
            Block(Black, 0, top - .215f, -.606f, 2.43f, .38f, .051f, .037f);
            Block(Backlight, -.96f, top - .215f, -.64f, .469f, .35f, .022f, .016f);


            for (int s = -1; s <= 1; s += 2)
            {
                Block(Trim, 1.326f * s, top - .216f, -.6f, .036f, .288f, .034f);
                Bolt(1.459f * s, top - .092f, -.607f, .018f); Bolt(1.459f * s, top - .338f, -.607f, .018f);
            }
            Block(Dark, 0, 2.909f, -.186f, 2.4f, .033f, .372f);
            Block(Black, 0, 2.98f, -.531f, 1.71f, .149f, .116f, .042f);
            Block(Status, 0, 2.98f, -.602f, 1.29f, .058f, .035f, .019f);
            for (int i = -2; i <= 2; i++) Block(Dark, i * .225f, 2.98f, -.624f, .016f, .088f, .023f);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 1.392f;
                // Recessed sliding track covers the flush seam of jamb and wall.
                Block(Dark, s * 1.205f, 1.45f, -.184f, .023f, 2.9f, .368f);
                Block(Trim, s * 1.194f, 1.45f, -.242f, .012f, 2.9f, .037f);
                Block(Dark, x, 1.51f, -.412f, .382f, 3.02f, .196f);
                Block(Body, x, 1.546f, -.531f, .326f, 2.958f, .105f, .06f);
                Block(Trim, s * 1.234f, 1.52f, -.475f, .05f, 2.97f, .156f);
                Block(Black, x, 1.966f, -.592f, .195f, 1.427f, .056f, .053f);
                Block(Lit, x, 1.981f, -.624f, med ? .103f : .061f, 1.263f, .021f, .022f);
                Block(Trim, x, 1.183f, -.587f, .313f, .092f, .089f, .027f);
                Block(Dark, x, .516f, -.547f, .349f, .98f, .189f, .044f);
                Block(Body, x, .557f, -.659f, .302f, .829f, .062f, .024f);
                Block(Paint, x, .549f, -.694f, .212f, .591f, .017f);
                if (!med) for (int i = 0; i < 4; i++)
                {
                    V p = new V(x, .302f + i * .135f, -.704f);
                    Face(Black, p - X * .105f - Y * .04f, p - X * .105f + Y * .032f, p + X * .105f + Y * .116f, p + X * .105f + Y * .044f);
                }
                if (med)
                {
                    Block(Marker, x, .56f, -.71f, .164f, .055f, .012f);
                    Block(Marker, x, .56f, -.71f, .055f, .165f, .012f);
                    Block(Paint, x, 1.068f, -.611f, .346f, .075f, .095f);
                    Block(Paint, x, 2.837f, -.602f, .316f, .075f, .083f);
                }
                else
                {
                    for (float y = .22f; y < .92f; y += .68f) for (int j = -1; j <= 1; j += 2) Bolt(x + j * .102f, y, -.693f, .018f);
                    Block(rail ? Trim : Body, x, 2.965f, -.601f, .337f, .411f, .122f, .067f);
                    for (int i = -1; i <= 1; i++) Block(Black, x, 2.965f + i * .066f, -.671f, .199f, .031f, .029f);
                    for (int i = 0; i < 5; i++) Block(Black, 1.363f * s, top - .355f + .069f * i, -.601f, .155f, .036f, .034f);
                }
                if (rail)
                {
                    Rod(Copper, new V(s * 1.115f, 3.22f, -.534f), new V(s * 1.115f, 3.22f, -.645f), .128f);
                    Rod(Dark, new V(s * 1.115f, 3.22f, -.65f), new V(s * 1.115f, 3.22f, -.669f), .092f);
                    Bolt(s * 1.115f, 3.22f, -.67f, .054f);
                }
                for (int i = 0; i < 4; i++) Block(Trim, s * (.824f + .094f * i), .032f, -.33f, .041f, .007f, .48f);
            }
            if (rail) for (int i = 0; i < 3; i++) Block(Trim, 0, 3.13f + i * .062f, -.557f, 1.776f, .027f, .094f);
            if (lab) for (int i = 0; i < 2; i++) Block(Edge, 0, 3.124f + i * .054f, -.546f, 2.19f, .018f, .071f);
            Block(Dark, 0, .026f, -.703f, 2.39f, .009f, .182f);
            for (int i = -7; i <= 7; i++)
            {
                V p = new V(i * .148f, .032f, -.702f);
                Face(med ? White : Paint, p - X * .071f - Z * .069f, p - X * .005f + Z * .069f, p + X * .071f + Z * .069f, p + X * .005f - Z * .069f);
            }


        }
        void Rib()
        {
            const float z = 0;
            Block(Dark, 0, H - .313f, z, 3.15f, .295f, .411f);
            Block(Body, 0, H - .459f, z, 2.86f, .14f, .334f);
            Block(Black, 0, H - .528f, z, 1.82f, .076f, .237f);
            Block(Lit, 0, H - .573f, z, 1.58f, .028f, .128f);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = 1.568f * s;
                Block(Body, x, H * .5f, z, .141f, H, .386f);
                Block(Dark, x, 1.425f, z, .176f, 2.66f, .307f);
                Block(Trim, x, 1.53f, z - .154f, .133f, 2.89f, .069f);
                Block(Paint, x, 1.34f, z, .192f, .218f, .42f);
                Block(Black, x, .414f, z, .219f, .758f, .391f);
                Block(Marker, x, .246f, z - .205f, .145f, .058f, .03f);
                Block(Body, x, 2.96f, z, .212f, .441f, .426f, .072f);
                if (!med)
                {
                    Bolt(x, 2.96f, z - .227f, .046f);
                    V a = new V(s * 1.54f, H - 1.302f, z), b = new V(s * .693f, H - .411f, z);
                    Plate(Body, (a + b) / 2, b - a, Z * .29f, .228f);
                    Plate(rail ? Trim : Dark, (a + b) / 2 - Z * .155f, b - a, Z * .051f, .123f);
                    for (int i = 0; i < 4; i++)
                    {
                        V p = V.Lerp(a, b, .16f + i * .208f); Bolt(p.x, p.y, z - .187f, .028f);
                    }
                }
                else
                {
                    Block(Body, x, 2.436f, z, .18f, .801f, .31f);
                    Block(Lit, x, 2.44f, z - .175f, .067f, .721f, .061f, .022f);
                    for (int i = 0; i < 5; i++) Block(Body, s * (1.49f - .082f * i), H - .713f + .058f * i, z, .164f, .543f, .351f);
                }
            }

        }
        void Bay(bool sign, bool upper)
        {
            const int s = 1;
            const float z = 0;
            // Face of wall is 1.7 m from center. Side features never extend into the door or vent cells.
            void Side(int mat, float x, float y, float length, float height, float thick, float cut = 0)
                => Plate(mat, new V(x * s, y, z), Z * length, Y * height, thick, cut);
            Side(Dark, 1.627f, .171f, 3.38f, .23f, .065f);
            Side(Trim, 1.605f, .286f, 3.39f, .032f, .041f);
            for (int i = -1; i <= 1; i++)
            {
                Block(Black, 1.581f * s, .166f, z + i * 1.15f, .041f, .09f, .533f);
                Block(Marker, 1.555f * s, .166f, z + i * 1.15f, .021f, .047f, .431f);
            }
            if (med)
            {
                Side(Paint, 1.617f, 1.015f, 3.518f, .129f, .071f);
                Side(Trim, 1.508f, 1.047f, 3.44f, .089f, .094f, .026f);
                for (int j = -1; j <= 1; j++) Block(Dark, 1.568f * s, 1.023f, z + 1.46f * j, .144f, .09f, .098f);
                if (upper)
                {
                    Side(Body, 1.647f, 3.21f, 3.46f, .143f, .14f);
                    Side(Lit, 1.581f, 3.177f, 3.07f, .039f, .023f);
                }
            }
            if (lab)
            {
                if (upper)
                {
                    Side(Body, 1.627f, 2.992f, 3.42f, .257f, .154f, .074f);
                    Side(Black, 1.544f, 2.971f, 3.153f, .145f, .045f);
                    for (int j = -1; j <= 1; j++) Block(Lit, 1.514f * s, 2.959f, z + 1.032f * j, .023f, .038f, .84f);
                }
                for (int j = -1; j <= 1; j += 2)
                {
                    float a = z + j * .915f;
                    Block(Body, s * 1.616f, .751f, a, .119f, .62f, .55f);
                    for (int q = 0; q < 6; q++) Block(Dark, 1.549f * s, .568f + .077f * q, a, .049f, .038f, .399f);
                }
            }
            if (rail)
            {
                for (int j = 0; j < 2; j++)
                {
                    float y = .64f + j * .25f;
                    Rod(j == 0 ? Copper : Trim, new V(1.546f * s, y, z - 1.883f), new V(1.546f * s, y, z + 1.883f), .078f);
                    for (int i = -1; i <= 1; i++) Rod(Dark, new V(1.546f * s, y, z + 1.29f * i - .052f), new V(1.546f * s, y, z + 1.29f * i + .052f), .105f);
                }
                if (upper)
                {
                    Side(Body, 1.618f, 2.918f, 3.458f, .073f, .148f);
                    for (int i = -1; i <= 1; i++)
                    {
                        Block(Black, 1.536f * s, 2.918f, z + 1.35f * i, .132f, .229f, .216f);
                        Block(Trim, 1.461f * s, 2.918f, z + 1.35f * i, .05f, .161f, .161f);
                    }
                }
            }
            if (sign)
            {
                Side(Dark, 1.659f, 2.25f, 1.721f, .594f, .098f, .067f);
                Side(med ? Paint : Black, 1.595f, 2.25f, 1.64f, .491f, .052f, .036f);

            }
        }
    }
}
