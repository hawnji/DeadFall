using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using V = UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace Deadfall.World
{
    public sealed partial class PassageKit
    {
        const int Red = 12, Gold = 13, Blue = 14, Wire = 15, Green = 16, Label = 17, Dial = 18;
        static readonly V Intake = new V(-.883f, 2.183f, -.155f);
        readonly List<Transform> fans = new List<Transform>();
        float power = 1, angle;

        void LateUpdate()
        {
            if (fans.Count == 0) return;
            power = MoveTowards(power, MapPropMotion.Blackout ? 0 : 1, Time.deltaTime * .85f);
            if (power == 0) return;
            angle = Repeat(angle + Time.deltaTime * power * (med ? 540 : rail ? 180 : 360), 360);
            var spin = Quaternion.AngleAxis(angle, Z);
            foreach (var fan in fans) fan.localRotation = spin;
        }

        internal void Services(V edge, V forward, int bays)
        {
            Place("Overhead services " + bays, edge, Quaternion.LookRotation(forward), () => Run(bays));
        }

        internal void Panel(V face, V outward)
        {
            var wall = Place("Service station", face, Quaternion.LookRotation(outward), Station).transform;
            var fan = Place("Extraction impeller", wall.TransformPoint(Intake - Z * .077f), wall.rotation, Impeller).transform;
            fan.SetParent(wall, true);
            fans.Add(fan);
            Text(wall, med ? "HEPA   /   RETURN" : lab ? "EXTRACT   /   03" : "EXHAUST   /   07", Intake.x - .042f, Intake.y - .622f, -.167f, .054f);
            Text(wall, lab ? "COOLANT   /   C–12" : med ? "MEDICAL GAS   /   02" : "PUMP   /   HL–07", .55f, 2.57f, -.204f, .084f, med ? White : Black);
            Text(wall, "PWR", 1.052f, 2.001f, -.299f, .07f, Black);
            LightAt(wall, new V(-.1f, 2.419f, -1.31f), rail ? .27f : med ? .047f : .28f, 2.83f, C(rail ? "FFD599" : med ? "C6F6ED" : "A6D6FF"));
        }
        // Continuous bent tube with transported rings, no buried caps at elbows.
        void Tube(int mat, float r, int sides, params V[] path)
        {
            V axis = V.zero; V[] last = null;
            for (int j = 0; j < path.Length; j++)
            {
                V d = (path[Min(j + 1, path.Length - 1)] - path[Max(0, j - 1)]).normalized;
                if (j == 0) axis = Abs(d.z) < .96f ? Z : Y;
                axis = V.ProjectOnPlane(axis, d).normalized;
                V b = V.Cross(d, axis);
                var ring = new V[sides];
                for (int i = 0; i < sides; i++) ring[i] = path[j] + r * (axis * Cos(i * 2 * PI / sides) + b * Sin(i * 2 * PI / sides));
                if (last != null) for (int i = 0; i < sides; i++) { int k = (i + 1) % sides; Face(mat, last[i], last[k], ring[k], ring[i]); }
                last = ring;
            }
        }
        V Rad(float angle) => X * Cos(angle) + Y * Sin(angle);
        void Circle(int mat, V p, float r, float wire, int n = 24)
        {
            Tube(mat, wire, 6, Enumerable.Range(0, n + 1).Select(i => p + Rad(i * 2 * PI / n) * r).ToArray());
        }
        void Disc(int m, V c, float r, float d, int n = 16) => Rod(m, c + Z * d / 2, c - Z * d / 2, r, n);
        void Flange(V p, V axis, float r, int color)
        {
            Rod(Dark, p - axis * .058f, p + axis * .058f, r * 1.22f, 12);
            for (int s = -1; s <= 1; s += 2) Rod(color, p + axis * .012f * s, p + axis * .052f * s, r * 1.42f, 12);
            V a = Abs(axis.x) > .95f ? Y : X, b = V.Cross(axis, a);
            for (int i = 0; i < 6; i++)
            {
                V q = p + (a * Cos(i * PI / 3) + b * Sin(i * PI / 3)) * r * 1.245f;
                Rod(Edge, q - axis * .069f, q + axis * .069f, .009f, 6);
            }
        }
        void Gauge(V p, float r, float angle)
        {
            Disc(Black, p, r * 1.21f, .109f, 24); Disc(Edge, p - Z * .058f, r * 1.09f, .042f, 24);
            p -= Z * .083f; Disc(Dial, p, r, .01f, 24); Circle(Gold, p - Z * .006f, r, .007f);
            for (int j = 0; j <= 16; j++)
            {
                V d = Rad((-.74f + j * 1.48f / 16) * PI + PI / 2);
                Plate(j < 4 ? Red : Black, p + d * r * .78f - Z * .009f, d * r * (j % 4 == 0 ? .26f : .13f), V.Cross(Z, d) * .006f, .006f);
            }
            Plate(Red, p + Rad(angle) * r * .27f - Z * .016f, Rad(angle) * r * .98f, V.Cross(Z, Rad(angle)) * .012f, .008f);
            Disc(Dark, p - Z * .021f, r * .14f, .018f, 10);
        }
        void Valve(V p, float r, int color)
        {
            Disc(Body, p, r * .57f, .17f); Disc(Gold, p - Z * .099f, r * .342f, .051f);
            Disc(Edge, p - Z * .16f, .028f, .136f); p -= Z * .215f;
            if (med)
            {
                Block(color, p.x, p.y, p.z, .219f, .046f, .033f, .011f);
                Disc(Edge, p - Z * .024f, .019f, .018f, 6);
            }
            else
            {
                Circle(color, p, r, .023f, 24);
                for (int j = 0; j < 5; j++) Rod(color, p, p + Rad(j * PI * .4f) * r, .013f, 6);
                Disc(color, p, .054f, .052f, 10); Disc(Edge, p - Z * .041f, .028f, .022f, 6);
            }
        }

        void Extractor(V p)
        {
            float x = p.x, y = p.y;
            Block(Dark, x, y, -.054f, 1.05f, 1.1f, .122f, .093f);
            Block(Body, x, y, -.114f, .996f, 1.054f, .057f, .069f);
            Disc(Black, p, .456f, .062f, 32);
            Circle(Trim, p - Z * .063f, .439f, .023f, 32);
            for (int i = 0; i < 8; i++)
            {
                V q = p + Rad(PI * .25f * i + PI / 8) * .497f;
                Bolt(q.x, q.y, -.15f, .019f);
            }
            for (int i = 0; i < 4; i++)
            {
                V q = p + Rad(i * .5f * PI + PI * .25f) * .61f;
                Bolt(q.x, q.y, -.146f, .022f);
            }
            Block(Black, x, y - .621f, -.095f, 1.015f, .128f, .112f, .023f);

            Disc(Label, new V(x + .412f, y - .62f, -.163f), .022f, .016f, 10);
            if (!med) for (int i = 0; i < 4; i++) Circle(Dark, p - Z * .148f, .13f + i * .077f, .008f, 24);
            int bars = med ? 10 : 7;
            for (int i = 0; i < bars; i++)
            {
                float h = .73f * (i / (float)(bars - 1) - .5f), w = med ? .46f : Sqrt(.419f * .419f - h * h);
                V a = p + Y * h - Z * .157f;
                Rod(med ? Body : Dark, a - X * w, a + X * w, med ? .009f : .008f, 6);
            }
            if (med)
            {
                for (int j = -1; j <= 1; j += 2)
                {
                    Block(Body, x + j * .465f, y, -.215f, .041f, .905f, .189f);
                    Block(Body, x, y + j * .448f, -.215f, .951f, .041f, .189f);
                    Block(Trim, x + j * .465f, y, -.309f, .055f, .91f, .074f, .019f);
                    Block(Trim, x, y + j * .452f, -.309f, .966f, .05f, .074f, .018f);
                }
            }
            else Circle(Body, p - Z * .15f, .422f, .018f, 32);
            for (int i = 0; i < 4; i++)
            {
                V d = Rad(i * PI / 2);
                Rod(Trim, p + d * .425f - Z * .15f, p + d * .425f - Z * .052f, .02f);
                Rod(Dark, p - Z * .17f, p - Z * .17f + d * .427f, .012f);
            }
            Disc(Body, p - Z * .172f, .087f, .028f); Disc(Paint, p - Z * .191f, .052f, .016f, 10);
            // Sheet-metal duct into the top plenum.
            float span = .151f;
            Block(Trim, x, y + .53f + span / 2, -.06f, .694f, span, .149f, .025f);
            for (float z = y + .56f; z < y + .69f; z += .55f) Block(Dark, x, z, -.084f, .731f, .044f, .18f);
            Block(Dark, x, y + .671f, -.082f, .744f, .058f, .197f, .013f);
        }
        void Impeller()
        {
            for (int i = 0; i < (med ? 8 : 6); i++)
            {
                float a = i * 2 * PI / (med ? 8 : 6);
                V d = Rad(a), t = Rad(a + PI / 2);
                V[] pts = { d * .055f - t * .032f, d * .343f - t * .115f, d * .396f - t * .026f, d * .357f + t * .141f, d * .095f + t * .046f };
                for (int j = 1; j < 4; j++)
                {
                    V u = pts[j], v = pts[j + 1];
                    Face(med ? Dark : Body, pts[0], v, (v + u) * .5f - Z * .012f, u);
                }
                Rod(Trim, pts[1] - Z * .007f, pts[2] - Z * .007f, .008f, 6);
            }
            Disc(Gold, V.zero, .101f, .04f);
        }

        void Station()
        {

            // Left-hand intake and a separate feeder box.
            Block(Dark, .562f, 2.064f, -.038f, 1.627f, 1.329f, .123f, .076f);
            Block(Body, .562f, 2.064f, -.108f, 1.554f, 1.266f, .041f, .053f);
            Block(Black, .307f, 2.049f, -.138f, .96f, 1.105f, .03f, .064f);
            for (int j = 0; j < 4; j++) Bolt(.56f + (j % 2 == 0 ? .717f : -.717f), 2.064f + (j < 2 ? .566f : -.566f), -.132f);
            Block(Paint, .55f, 2.57f, -.169f, 1.376f, .144f, .052f, .016f);

            // Tall supply run and wall elbows. Each line returns into a recessed socket.
            int shafts = med ? 3 : 2;
            for (int i = 0; i < shafts; i++)
            {
                float x = med ? .007f + i * .296f : .058f + i * .48f;
                float height = H - .873f - i * .173f;
                float radius = med ? .034f : rail ? .094f : .073f;
                int c = med ? Gold : i == 0 ? Copper : Trim;
                int stripe = med ? new[] { Green, Blue, Paint }[i] : i == 0 ? Red : Blue;
                float u = x + .093f;

                Disc(Dark, new V(u, height + .05f, -.051f), radius * 1.33f, .116f);
                Disc(Edge, new V(u, height + .05f, -.117f), radius * 1.18f, .034f);
                Tube(c, radius, 12, new V(x, 1.58f, .026f), new V(x, 1.58f, -.198f), new V(x, 1.6f, -.256f),
                    new V(x, 1.656f, -.298f), new V(x, 1.733f, -.309f), new V(x, 2.318f, -.309f),
                    new V(x, 2.371f, -.281f), new V(x, 2.411f, -.219f), new V(x, 2.411f, -.041f));
                Tube(c, radius, 12, new V(u, 2.694f, -.017f), new V(u, 2.74f, -.201f), new V(u, 2.829f, -.268f),
                    new V(u, 2.93f, -.276f), new V(u, height - .142f, -.276f), new V(u, height - .043f, -.266f),
                    new V(u, height + .036f, -.187f), new V(u, height + .05f, .05f));
                for (int k = 0; k < 2; k++)
                {
                    V p = new V(x, k == 0 ? 1.719f : 2.255f, -.309f);
                    if (!med) Flange(p, Y, radius, Body);
                    else Rod(Trim, p - Y * .037f, p + Y * .037f, .055f);
                }
                Rod(stripe, new V(u, 2.944f, -.276f), new V(u, 3.103f, -.276f), radius + .005f);
                if (!med) Flange(new V(u, 3.19f, -.276f), Y, radius, Dark);
                Disc(Dark, new V(x, 1.58f, -.15f), radius * 1.49f, .066f);
                Valve(new V(x, 1.933f, -.318f), rail ? .164f : .146f, stripe);
                Gauge(new V(x, 2.267f, -.433f), med ? .083f : .111f, .91f + i * .871f);
            }
            // Service breaker, coloured signal leads and protected flexible conduit.
            Block(Dark, 1.052f, 2.02f, -.181f, .428f, .816f, .164f, .049f);
            Block(Trim, 1.052f, 2.02f, -.266f, .395f, .775f, .052f, .026f);
            Block(Black, 1.052f, 2.225f, -.298f, .317f, .211f, .021f, .013f);
            for (int i = 0; i < 6; i++) Block(i < 4 ? Label : Body, .932f + i * .047f, 2.222f, -.315f, .025f, .096f, .016f);
            for (int i = 0; i < 5; i++) Block(Dark, 1.052f, 1.705f + .042f * i, -.297f, .278f, .021f, .026f);

            for (int i = 0; i < 3; i++)
            {
                float x = .931f + i * .114f;
                Rod(Dark, new V(x, 1.655f, -.209f), new V(x, 1.529f, -.209f), .036f);
                Tube(i == 2 ? Red : Black, .018f, 7, new V(x, 1.54f, -.209f), new V(x, 1.47f, -.21f), new V(x + .043f, 1.412f, -.222f),
                 new V(1.263f + i * .054f, 1.398f + i * .025f, -.221f), new V(1.335f + i * .042f, 1.473f + i * .046f, -.218f),
                 new V(1.34f + i * .041f, 2.732f + i * .04f, -.181f), new V(1.273f + i * .044f, 2.808f + i * .047f, -.167f),
                 new V(.87f + i * .042f, 2.907f + i * .051f, -.167f), new V(.826f + i * .043f, 3.063f, -.166f), new V(.826f + i * .043f, H - .48f, -.166f));
            }
            for (int i = 0; i < 3; i++) Block(Edge, 1.379f, 1.693f + i * .438f, -.22f, .173f, .037f, .084f);

            Extractor(Intake);
        }
        void Run(int bays)
        {
            float L = bays * 4f;
            // Three trunk pipes, spaced couplings, inspection bands and suspended steel brackets.
            for (int i = 0; i < 3; i++)
            {
                float x = -1.50f + i * .255f, y = H - .52f;
                float r = (med ? .056f : rail ? .112f : .093f) - i * .013f;
                int c = med ? (i == 0 ? Trim : Gold) : rail ? (i == 0 ? Copper : i == 1 ? Body : Trim) : new[] { Copper, Trim, Blue }[i];
                Rod(c, new V(x, y, -L + .39f), new V(x, y, -.521f), r, 14);
                Rod(Black, new V(x, y, -.753f), new V(x, y, -.525f), r * 1.18f, 14);
                for (int j = 1; j < bays; j++)
                {
                    Rod(Dark, new V(x, y, -4 * j - .221f), new V(x, y, -4 * j + .221f), r * 1.082f, 12);
                }
                for (int j = 0; j < bays; j++)
                {
                    V p = new V(x, y, -1.188f - j * 4 - i * .177f);
                    Flange(p, Z, r, Trim);
                    for (int k = 0; k < 2; k++)
                    {
                        V m = p - Z * (.179f + k * .132f);
                        Rod(k == 0 ? new[] { Paint, Red, Blue }[i] : White, m, m - Z * (k == 0 ? .116f : .046f), r + .005f, 12);
                    }
                    V q = p - Z * 1.789f; Rod(Dark, q, q - Z * .079f, r + .021f);
                    Rod(Edge, q - Z * .018f, q - Z * .06f, r + .024f);
                }
            }
            for (int j = 0; j < bays; j++)
            {
                float z = -3.16f - j * 4;
                Block(Dark, -1.237f, H - .662f, z, .889f, .074f, .103f);
                for (int i = 0; i < 2; i++)
                {
                    float x = -1.642f + i * .8f;
                    Rod(Edge, new V(x, H - .045f, z), new V(x, H - .709f, z), .019f);
                    Block(Body, x, H - .151f, z, .1f, .323f, .129f);
                }
            }
            Block(Dark, -1.247f, H - .467f, -.49f, .904f, .464f, .341f, .06f);
            Block(Trim, -1.247f, H - .467f, -.675f, .895f, .44f, .067f, .05f);
            // Folded sheet plenum opposite the hot lines. Raised ribs, access plates and return slots.
            for (int j = 0; j < bays * 2; j++)
            {
                float z = -1 - 2 * j, y = H - .691f;
                Block(med ? Trim : Body, 1.318f, y, z, .565f, .428f, 1.977f, .066f);
                Block(Trim, 1.318f, y, z + .932f, .616f, .482f, .082f, .073f);
                Block(Dark, 1.318f, y, z + .867f, .608f, .473f, .039f, .068f);
                Block(Black, 1.32f, y - .22f, z, .393f, .027f, 1.285f);
                for (int n = -8; n <= 8; n++) Block(Trim, 1.32f, y - .244f, z + .071f * n, .382f, .04f, .03f);
                for (int s = -1; s <= 1; s += 2)
                {
                    V a = new V(1.026f, y - .14f * s, z - .79f), b = new V(1.026f, y + .14f * s, z + .79f);
                    Plate(Trim, (a + b) / 2, b - a, X * .012f, .026f);
                }
            }
            // Cable tray along the duct. Slack between clamps varies with the site's upkeep.
            for (int i = 0; i < (med ? 3 : 5); i++)
            {
                float x = 1.035f + i * .067f, y = H - 1.066f;
                int c = new[] { Black, rail ? Copper : Red, Wire, Paint, Blue }[i];
                var points = new List<V>();
                for (int j = 0; j <= 24 * bays; j++)
                {
                    float z = -.885f - j * (L - 1.77f) / (24 * bays);
                    float t = (z + 4) % 4;
                    x = 1.035f + i * .067f - .199f * Exp(-Pow((z % 4 + 2) / 1.16f, 4));
                    points.Add(new V(x + .032f * Sin(z * 2 + i), y - (med ? .075f : rail ? .317f : .238f) * Pow(Sin(t * PI / 4), 2) * (1 - i * .095f), z));
                }
                Tube(c, i == 0 ? .029f : .02f, 6, points.ToArray());
            }
            for (int j = 0; j <= bays; j++)
            {
                float z = j == 0 ? -.942f : j == bays ? -L + .942f : -4f * j;
                float y = H - 1.066f - (med ? .075f : rail ? .317f : .238f) * Pow(Sin(z * PI / 4), 2) * .85f;
                Block(Body, 1.393f, (H - .88f + y) / 2, z, .068f, H - .74f - y, .126f);
                Block(Trim, 1.174f, y - .055f, z, .492f, .057f, .1f);
                if (j == 0 || j == bays)
                {
                    Block(Body, 1.214f, (H - .80f + y) / 2, z, .529f, H - .58f - y, .197f, .042f);
                    Block(Black, 1.214f, y, z + (j == 0 ? -.103f : .103f), .455f, .143f, .045f, .02f);
                }
            }
        }
        void Header()
        {
            // Feeder loops enter the frame controller above the lintel.
            float gap = med ? 3.57f : rail ? 3.8f : 3.67f;
            for (int j = 0; j < 2; j++)
            {
                float x = j == 0 ? -.918f : .918f;
                Block(Dark, x, gap + .108f, -.434f, .365f, .219f, .192f, .032f);
                Block(Paint, x, gap + .138f, -.548f, .198f, .031f, .055f);
                for (int i = 0; i < 3; i++)
                {
                    float a = x + .06f * (i - 1), b = Sign(x) * (1.31f + .075f * i);
                    Tube(i == 1 ? Copper : Black, .02f, 6, new V(a, gap + .194f, -.455f), new V(a, gap + .284f, -.472f),
                      new V(a + Sign(x) * .112f, gap + .342f + i * .034f, -.487f), new V(b, gap + .347f + i * .043f, -.459f), new V(b, gap + .359f + i * .043f, -.24f));
                }
            }
            // Louver over the gate, with a perforated dark recess.
            float mid = (gap + H - .26f) / 2;
            Block(Dark, 0, mid, -.389f, 1.337f, .454f, .182f, .06f);
            Block(Trim, 0, mid, -.48f, 1.286f, .421f, .071f, .054f);
            Block(Black, 0, mid, -.523f, 1.173f, .318f, .037f, .031f);
            for (int i = -2; i <= 2; i++) Plate(Body, new V(0, mid + .056f * i, -.561f), X * 1.148f, Y * .029f + Z * .079f, .016f);
            for (int s = -1; s <= 1; s += 2) Block(Trim, s * .36f, mid, -.61f, .018f, .32f, .029f);

        }

    }
}
