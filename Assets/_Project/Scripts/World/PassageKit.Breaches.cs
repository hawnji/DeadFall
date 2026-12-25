using System.Collections;
using UnityEngine;
using Deadfall.Core;
using V = UnityEngine.Vector3;
using Q = UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace Deadfall.World
{
    public sealed partial class PassageKit
    {
        const int Pine = 19, Oak = 20, Scratch = 21, Bark = 22, Void = 23;

        Transform Piece(string id, System.Action draw, V position, Transform owner, Q? rot = null)
        {
            var t = Place(id, V.zero, Q.identity, draw).transform;
            t.SetParent(owner, false); t.localPosition = position; t.localRotation = rot ?? Q.identity; return t;
        }
        void Rivet(float x, float y, float z, float r = .022f)
        {
            Disc(Black, new V(x, y, z), r * 1.43f, .009f, 10); Bolt(x, y, z - .004f, r);
        }
        void CrossMark(float x, float y, float z, float size, int tint)
        {
            Block(tint, x, y, z, size, size * .33f, .012f);
            Block(tint, x, y, z - .001f, size * .33f, size, .013f);
        }
        void Stripes(float x, float y, float z, int n, float pitch, float h, int color)
        {
            Block(Black, x, y, z, (n + .5f) * pitch, h + .014f, .015f, .006f);
            for (int i = 0; i < n; i++) Plate(color, new V(x + (i - (n - 1) * .5f) * pitch, y, z - .009f), X * pitch * .49f, Y * h + X * pitch * .69f, .005f);
        }
        void Mouth()
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 1.221f;
                Block(Black, x, 1.264f, -.202f, .317f, 2.524f, .39f, .036f);
                Block(Body, x, 1.26f, -.392f, .296f, 2.524f, .115f, .038f);
                Block(rail ? Copper : Trim, x + s * .123f, 1.25f, -.467f, .049f, 2.45f, .058f, .014f);
                Block(Dark, x - .06f * s, 1.23f, -.458f, .136f, 2.42f, .054f, .022f);
                for (int j = 0; j < 13; j++)
                {
                    float h = .16f + j * .177f;
                    Block(Black, x - .062f * s, h, -.488f, .069f, .095f, .016f, .02f);
                    if (j % 2 == 0) Rivet(x + .054f * s, h, -.456f);
                }
                for (int j = 0; j < 2; j++)
                {
                    float h = .206f + j * 2.115f;
                    Block(Dark, x, h, -.468f, .363f, .35f, .114f, .043f);
                    Block(rail ? Paint : Trim, x, h, -.523f, .324f, .307f, .044f, .03f);
                    for (int a = -1; a <= 1; a += 2) for (int b = -1; b <= 1; b += 2) Rivet(x + a * .116f, h + b * .099f, -.549f);
                    Block(Black, x, h, -.548f, .163f, .059f, .02f, .02f);
                }
                // Receding ribs stay outside the spawn lane.
                for (int j = 0; j < 3; j++)
                {
                    float z = .14f + .45f * j;
                    Block(Dark, s * 1.051f, 1.24f, z, .126f, 2.47f, .108f);
                    Block(Body, s * 1.029f, 1.24f, z - .052f, .071f, 2.46f, .024f);
                    for (int k = 0; k < 3; k++) Block(Status, s * .999f, 1.975f + k * .122f, z - .068f, .022f, .087f, .017f);
                    if (s == 1) Block(Dark, 0, 2.462f, z, 2.13f, .081f, .106f);
                }
                if (rail)
                {
                    Rod(Copper, new V(s * 1.453f, .22f, -.415f), new V(s * 1.453f, 2.683f, -.415f), .055f);
                    for (int j = 0; j < 4; j++) Flange(new V(s * 1.453f, .4f + j * .64f, -.415f), Y, .055f, Dark);
                }
                else
                {
                    Block(med ? Trim : Body, s * 1.42f, 1.394f, -.36f, .122f, 1.926f, .155f, .04f);
                    Block(Paint, s * 1.42f, 1.394f, -.442f, .071f, 1.726f, .03f, .021f);
                    for (int j = 0; j < 3; j++) Block(med ? Lit : Marker, s * 1.42f, 1.883f + j * .11f, -.461f, .045f, .079f, .014f);
                }
            }
            Block(Dark, 0, 2.684f, -.305f, 2.997f, .423f, .326f, .084f);
            Block(rail ? Copper : Trim, 0, 2.69f, -.476f, 2.922f, .386f, .068f, .066f);
            Block(Black, 0, 2.712f, -.524f, 1.836f, .253f, .06f, .038f);
            Block(Paint, -.702f, 2.712f, -.558f, .357f, .223f, .026f, .022f);
            if (med) CrossMark(-.7f, 2.71f, -.577f, .16f, White);
            for (int s = -1; s <= 1; s += 2)
            {
                Block(Dark, s * 1.168f, 2.694f, -.521f, .411f, .241f, .066f, .05f);
                Block(Red, s * 1.168f, 2.694f, -.561f, .341f, .176f, .037f, .043f);
                for (int j = -2; j <= 2; j++) Block(Status, s * 1.168f + j * .059f, 2.695f, -.586f, .04f, .115f, .029f, .012f);
                for (int j = -1; j < 2; j += 2) Rivet(s * 1.379f, 2.69f + j * .108f, -.516f);
            }
            Stripes(0, 2.503f, -.513f, 21, .098f, .065f, med ? White : Paint);
            Block(Black, 0, .032f, -.459f, 2.257f, .039f, .554f);
            for (int i = -8; i <= 8; i++) Plate(med ? Trim : Paint, new V(i * .122f, .055f, -.452f), X * .068f, Z * .33f + X * .128f, .012f);
            for (int s = -1; s <= 1; s += 2) Block(Edge, 0, .056f, -.457f + s * .23f, 2.231f, .019f, .037f);
        }
        void Timber(int i, int s)
        {
            var rng = new System.Random(38 + 21 * i + s);
            float R() => (float)rng.NextDouble();
            float dx = -s * .66f;
            int wood = i % 2 == 0 ? Pine : Oak;
            float[] jag = { -.09f, .111f, -.157f, .07f, -.029f, .219f, -.028f, .065f, -.113f, .021f, -.067f };
            V W(int n, bool torn) => new V(dx + (torn ? jag[n] * (i % 2 == 0 ? 1 : -1) + .094f * Sin(i * 4) : s * (1.312f + .013f * Sin(n * 7 + i))), -.122f + .0244f * n, 0);
            V thick = Z * .042f;
            for (int k = 0; k < 10; k++)
            {
                V a = W(k, s == 1), b = W(k + 1, s == 1), c = W(k + 1, s < 0), d = W(k, s < 0);
                Face(wood, a - thick, b - thick, c - thick, d - thick); Face(wood, d + thick, c + thick, b + thick, a + thick);
                Face(Scratch, a + thick, b + thick, b - thick, a - thick); Face(Oak, d - thick, c - thick, c + thick, d + thick);
                if (k == 0) Face(Bark, a + thick, d + thick, d - thick, a - thick);
                if (k == 9) Face(Scratch, b - thick, c - thick, c + thick, b + thick);
            }
            for (int j = 0; j < 38; j++)
            {
                float x = s * (.41f + R() * .749f) + dx, y = (R() - .5f) * .229f;
                Plate(j % 3 == 0 ? Scratch : Bark, new V(x, y, -.043f), X * (.024f + .147f * R()) + Y * .003f, Y * (.0015f + .004f * R()), .002f);
            }
            if ((i + s + 4) % 3 != 0)
            {
                for (int j = 0; j < 2; j++) Plate(med ? White : rail ? Paint : Red, new V(s * (.854f + j * .092f) + dx, 0, -.046f), X * .061f, Y * .239f + X * .077f, .004f);
            }
            if (i % 2 == 1 || s == 1)
            {
                Block(Dark, s * .51f, 0, -.048f, .138f, .208f, .015f, .019f);
                Block(rail ? Copper : Edge, s * .51f, 0, -.057f, .118f, .188f, .011f, .017f);
            }
            for (int j = -1; j <= 1; j += 2) Rivet(s * .51f + .014f * j, j * .055f, -.067f, .017f);
        }

        internal sealed class BoardRig
        {
            readonly PassageKit kit;
            readonly Transform pivot;
            Coroutine motion;
            readonly Transform[,] boards = new Transform[5, 2];
            readonly Transform[] spars = new Transform[5];
            Transform[] chips = new Transform[14];
            Transform[,] fasteners = new Transform[5, 3];
            static readonly float[] tilt = { 3.6f, -5.4f, 4, -4.8f, 3.9f };

            internal BoardRig(PassageKit kit, Transform pivot)
            {
                this.kit = kit;
                this.pivot = pivot;
                var body = kit.Piece("Breach surround", kit.Mouth, V.zero, pivot);
                kit.Text(body, kit.lab ? "CONTAINMENT" : kit.med ? "ISOLATION" : "TRACK ACCESS", .193f, 2.715f, -.561f, .119f);
                if (!kit.med) kit.Text(body, kit.lab ? "B4" : "07", -.702f, 2.71f, -.578f, .156f, Black);
                kit.LightAt(body, new V(0, 2.265f, .462f), 1.18f, 2.62f, C("FF3210"));
                for (int i = 0; i < 5; i++)
                {
                    var a = spars[i] = new GameObject("Timber " + i).transform; a.SetParent(pivot, false);
                    for (int j = 0; j < 2; j++)
                    {
                        int s = 2 * j - 1;
                        boards[i, j] = kit.Piece("Split " + i + " " + s, () => kit.Timber(i, s), X * s * .66f, a);
                    }
                    for (int k = 0; k < 3; k++) fasteners[i, k] = kit.Piece("Hammer pin", () => { kit.Rod(Dark, Z * .03f, -Z * .023f, .009f, 8); kit.Disc(Edge, -Z * .024f, .022f, .011f, 10); }, V.zero, a);
                }

                Pose(5, 5, -1);
            }
            internal void Change(int from, int count, bool animate)
            {
                if (motion != null) kit.StopCoroutine(motion);
                if (!animate || !kit.isActiveAndEnabled) { Pose(count, count, -1); motion = null; return; }
                motion = kit.StartCoroutine(Animate(from, count));
            }
            IEnumerator Animate(int from, int count)
            {
                if (from > count && !chips[0])
                {
                    for (int j = 0; j < chips.Length; j++) chips[j] = kit.Piece("Splinter " + j % 6, () => kit.Block(j % 2 == 1 ? Scratch : Oak, 0, 0, 0, .133f + .046f * (j % 3), .024f, .021f, .01f), V.zero, pivot);
                }
                double start = Time.timeAsDouble;
                while (Time.timeAsDouble - start < .72)
                {
                    Pose(from, count, (float)(Time.timeAsDouble - start)); yield return null;
                }
                Pose(count, count, -1); motion = null;
            }
            void Pose(int from, int count, float age)
            {
                bool repair = count > from;
                for (int i = 0; i < 5; i++)
                {
                    bool active = age >= 0 && i >= Min(count, from) && i < Max(count, from);
                    var t = spars[i]; t.gameObject.SetActive(i < count || (active && age < .72f));
                    float g = active && repair ? 1 - SmoothStep(0, 1, age / .206f) : 0;
                    float kick = 0;
                    if (active && repair) for (int k = 0; k < 3; k++) kick += .067f * Exp(-Max(0, age - BreachBarricade.NailGapSeconds * k) * 36) * (age >= BreachBarricade.NailGapSeconds * k ? 1 : 0);
                    for (int k = 0; k < 3; k++)
                    {
                        var pin = fasteners[i, k]; pin.gameObject.SetActive(i < count);
                        float gap = active && repair ? Clamp01((BreachBarricade.NailGapSeconds * k + .09f - age) / .09f) : 0;
                        pin.localPosition = new V((k == 1 ? 1 : -1) * (k == 2 ? 1.035f : 1.17f), k == 2 ? -.034f : 0, -.067f - .075f * gap);
                    }
                    t.localPosition = new V(-g * .235f, .34f + .466f * i - .293f * g, -.597f - .526f * g + kick * .6f);
                    t.localRotation = Q.Euler(17 * g, 21 * g, (kit.med ? -tilt[i] * .86f : kit.rail ? tilt[i] * 1.12f : tilt[i]) - 14 * g);
                    for (int j = 0; j < 2; j++)
                    {
                        int s = j * 2 - 1;
                        float a = active && !repair ? Max(0, age) : 0;
                        var half = boards[i, j];
                        half.localPosition = new V(s * (.66f + .47f * a), a * (1.14f + s * .22f) - 6.52f * a * a, -a * (1.12f + .36f * s));
                        half.localRotation = Q.Euler(a * (130 + i * 21), s * a * 107, s * a * (158 + i * 9));
                        half.localScale = V.one * (1 - SmoothStep(0, 1, (a - .46f) / .24f));
                    }
                }
                if (!chips[0]) return;
                for (int j = 0; j < chips.Length; j++)
                {
                    float a = age; var t = chips[j];
                    t.gameObject.SetActive(a >= 0 && a < .561f && !repair);
                    t.localPosition = new V(Sin(17 * j) * a * 2.163f, .34f + .466f * count + a * (1.43f + Cos(j * 4) * 2.49f) - 6 * a * a, -.66f - a * (1 + Sin(j) * .87f));
                    t.localRotation = Q.Euler(531 * a, j * 239 * a, j * 67 + 381 * a);
                    t.localScale = V.one * (1 - SmoothStep(0, 1, (a - .21f) / .35f));
                }
            }

        }
        void Surround()
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * .622f;
                Block(Dark, x, .756f, -.209f, .183f, 1.512f, .425f, .034f);
                Block(rail ? Copper : Trim, x, .757f, -.433f, .151f, 1.487f, .072f, .032f);
                Block(Body, x, .745f, -.476f, .101f, 1.167f, .027f, .02f);
                for (int k = 0; k < 5; k++) Rivet(x, .224f + k * .268f, -.497f, .016f);
                for (int k = 0; k < 2; k++)
                {
                    Block(Black, x, .09f + k * 1.311f, -.472f, .146f, .139f, .074f, .025f);
                    Rivet(x, .09f + k * 1.311f, -.513f);
                }
                if (rail) Rod(Copper, new V(x * 1.206f, .085f, -.364f), new V(x * 1.206f, 1.574f, -.364f), .046f);
            }
            Block(Dark, 0, 1.537f, -.224f, 1.436f, .19f, .467f, .031f);
            Block(med ? Trim : Body, 0, 1.56f, -.459f, 1.408f, .169f, .068f, .032f);
            Block(Black, 0, 1.563f, -.498f, .748f, .135f, .023f, .014f);
            for (int s = -1; s <= 1; s += 2)
            {
                if (med) CrossMark(.539f * s, 1.56f, -.503f, .106f, Paint);
                else Stripes(.53f * s, 1.564f, -.5f, 4, .061f, .066f, Paint);
            }
            Block(Dark, 0, .042f, -.221f, 1.258f, .067f, .552f);
            Block(Edge, 0, .072f, -.484f, 1.137f, .022f, .072f);
            for (int k = 0; k < 3; k++)
            {
                float z = .122f + k * .28f;
                for (int s = -1; s <= 1; s += 2) Block(Body, s * .525f, .757f, z, .05f, 1.421f, .048f);
                Block(Body, 0, 1.419f, z, 1.08f, .054f, .048f);
            }
        }
        void Fin(int n)
        {
            Block(Black, 0, 0, .026f, 1.065f, .231f, .052f);
            int col = med ? Trim : rail ? Copper : Body;
            if (rail)
            {
                Plate(Body, V.zero, X * 1.058f, Y * .196f + Z * .046f, .027f, .021f);
                for (int i = -5; i <= 5; i++)
                {
                    Block(Black, i * .081f, 0, -.027f, .048f, .123f, .036f, .019f);
                    Block(Trim, i * .081f, .053f, -.043f, .045f, .011f, .017f);
                }
                Block(Copper, 0, -.09f, -.048f, 1.059f, .027f, .048f);
            }
            else
            {
                for (int j = 0; j < 2; j++)
                {
                    V p = Y * (-.052f + j * .11f);
                    Plate(col, p, X * 1.048f, Y * .084f + Z * .066f, .025f, .012f);
                    Block(med ? Body : Trim, 0, p.y - .041f, -.038f, 1.05f, .018f, .025f, .007f);
                }
            }
            if (n == 2)
            {
                Block(Dark, 0, 0, -.064f, .371f, .11f, .042f, .027f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Rivet(.136f * s, .013f, -.089f, .014f);
                    Rod(Edge, new V(s * .099f, 0, -.077f), new V(s * .099f, 0, -.159f), .019f);
                }
                Rod(Edge, new V(-.115f, 0, -.159f), new V(.115f, 0, -.159f), .019f);
            }
        }

        internal sealed class PanelRig
        {
            readonly PassageKit kit;
            Coroutine motion;
            readonly Transform[] fins = new Transform[6], locks = new Transform[2];
            internal PanelRig(PassageKit kit, Transform pivot)
            {
                this.kit = kit;
                var frame = kit.Piece("Access lining", kit.Surround, V.zero, pivot);
                kit.Text(frame, kit.lab ? "AIR RETURN   /   04" : kit.med ? "LAUNDRY   /   06" : "DRAIN   /   09", 0, 1.56f, -.514f, .062f);
                for (int j = 0; j < 6; j++) fins[j] = kit.Piece("Grille " + (j == 2 ? "handle" : "blade"), () => kit.Fin(j), V.zero, pivot);
                for (int j = 0; j < 2; j++) locks[j] = kit.Piece("Grille seam", () =>
                {
                    kit.Block(Dark, 0, 0, 0, .077f, 1.369f, .081f, .019f);
                    kit.Block(kit.med ? Paint : Trim, 0, 0, -.044f, .061f, 1.353f, .03f, .012f);
                    for (int i = -2; i <= 2; i++) kit.Rivet(0, i * .29f, -.062f, .012f);
                    for (int i = -1; i <= 1; i += 2) kit.Block(Red, 0, i * .535f, -.061f, .063f, .094f, .01f);
                }, V.zero, pivot);
                SecretPose(-1, 0);
            }
            void SecretPose(float age, float dent)
            {
                for (int j = 0; j < 8; j++)
                {
                    var p = j < 6 ? fins[j] : locks[j - 6];
                    float a = Max(0, age - Abs(2 - j) * .019f);
                    int s = j % 2 == 0 ? -1 : 1;
                    float y = j < 6 ? .192f + j * .226f : .761f;
                    float flex = dent * Exp(-Abs(j - 2) * .84f);
                    p.localPosition = new V((j < 6 ? 0 : s * .48f) + s * a * (.51f + .127f * Sin(j)), y + (.97f + .5f * Cos(j)) * a - 6.56f * a * a,
                        (j < 6 ? -.337f : -.413f) + flex * .073f + a * (1.065f + .638f * Cos(3 * j)));
                    p.localRotation = Q.Euler(j < 6 ? (-flex * 13 + a * 233 * s) : a * 67, flex * 8 + s * a * 121, s * (j == 4 ? 2.2f : 0) + s * a * (49 + j * 24));
                    p.localScale = V.one * (1 - SmoothStep(0, 1, (a - .447f) / .24f));
                    p.gameObject.SetActive(age < .827f);
                }
            }

            internal void Hit(bool broken, bool animate = true)
            {
                if (motion != null) kit.StopCoroutine(motion);
                if (!animate || !kit.isActiveAndEnabled) { SecretPose(broken ? 1 : -1, .67f); motion = null; return; }
                motion = kit.StartCoroutine(Bend(broken));
            }
            IEnumerator Bend(bool broken)
            {
                double start = Time.timeAsDouble;
                while (Time.timeAsDouble - start < .84)
                {
                    float t = (float)(Time.timeAsDouble - start);
                    SecretPose(broken ? t : -1, .67f + .62f * Cos(40 * t) * Exp(-6 * t));
                    yield return null;
                }
                SecretPose(broken ? 1 : -1, .67f); motion = null;
            }
        }
        void Rim()
        {
            Block(Void, 0, 0, -.028f, .863f, .866f, .013f, .052f);
            for (int s = -1; s <= 1; s += 2)
            {
                Block(Dark, s * .425f, 0, -.022f, .094f, .905f, .042f, .024f);
                Block(rail ? Copper : Trim, s * .425f, 0, -.046f, .082f, .891f, .018f, .021f);
                Block(Dark, 0, s * .421f, -.024f, .791f, .098f, .052f, .011f);
                Block(Body, 0, s * .423f, -.054f, .741f, .084f, .025f, .014f);
                for (int i = -2; i <= 2; i++) Rivet(.424f * s, i * .195f, -.057f, .013f);
                for (int i = -1; i <= 1; i += 2) Rivet(i * .339f, s * .423f, -.065f, .013f);
                Rod(Dark, new V(s * .232f - .069f, .377f, -.079f), new V(s * .232f + .069f, .377f, -.079f), .027f);
                Rod(Edge, new V(s * .232f - .042f, .377f, -.079f), new V(s * .232f + .042f, .377f, -.079f), .03f);
            }
            Stripes(0, -.423f, -.072f, 10, .051f, .047f, med ? White : Paint);
            for (int s = -1; s <= 1; s += 2)
            {
                Block(Dark, .356f * s, 0, -.046f, .045f, .772f, .02f);
                Block(Dark, 0, .355f * s, -.046f, .672f, .046f, .02f);
                for (int j = -2; j <= 2; j++) Block(Status, .344f * s, j * .118f, -.057f, .009f, .079f, .008f);
            }
        }
        void Lid()
        {
            float c = -.377f;
            for (int s = -1; s <= 1; s += 2)
            {
                Block(Body, s * .348f, c, 0, .046f, .737f, .041f, .013f);
                Block(Body, 0, c + s * .345f, 0, .681f, .049f, .041f, .011f);
            }
            if (lab)
            {
                for (int j = -4; j <= 4; j++)
                {
                    Block(Trim, j * .07f, c, 0, .035f, .661f, .056f, .013f);
                    Block(Edge, j * .07f, c, -.028f, .011f, .633f, .006f);
                }
                for (int s = -1; s <= 1; s += 2) Block(Body, 0, c + s * .162f, -.028f, .649f, .031f, .021f);
            }
            else if (med)
            {
                for (int j = -6; j <= 6; j++) Plate(Trim, new V(0, c + j * .049f, 0), X * .665f, Y * .032f + Z * .029f, .019f, .006f);
                Block(Paint, 0, c, -.03f, .144f, .144f, .029f, .026f); CrossMark(0, c, -.052f, .103f, White);
            }
            else
            {
                for (int s = -1; s <= 1; s += 2) for (int j = -6; j <= 6; j++)
                {
                    float d = Abs(j) * .047f;
                    Plate(s < 0 ? Trim : Body, new V(j * .047f, c - j * s * .047f, -.012f * s), (X + s * Y) * (.658f - 2 * d), (Y - s * X) * .016f, .024f);
                }
                for (int s = -1; s <= 1; s += 2) Block(Copper, s * .173f, c, -.035f, .031f, .666f, .033f);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Block(Edge, s * .232f, -.052f, -.024f, .075f, .111f, .021f, .012f);
                Rivet(s * .232f, -.078f, -.036f, .011f);
            }
            Block(Black, 0, -.682f, -.031f, .228f, .072f, .053f, .018f);
            Block(Trim, 0, -.693f, -.063f, .128f, .021f, .027f, .009f);
        }

        internal Transform Grate(Transform pivot)
        {
            var t = Piece("Drain rim", Rim, V.zero, pivot, Q.Euler(90, 0, 0));
            return Piece("Crawl grille", Lid, new V(0, .377f, -.087f), t);
        }
    }
}
