using System.Collections.Generic;
using System.Linq;
using Deadfall.Core;
using Deadfall.Rules.World;
using UnityEngine;
using V = UnityEngine.Vector3;

namespace Deadfall.World
{
    /// <summary>Map-owned visual parts. Each mesh variant is baked once, then shared by every instance.</summary>
    public sealed partial class PassageKit : MonoBehaviour
    {
        private bool med, rail;
        private bool lab => !med && !rail;
        private float H;
        private Material[] mats;
        private Color lightColor;
        private Font font;
        private Material lettering;
        private readonly List<Material> owned = new List<Material>();
        private readonly Dictionary<string, (Mesh mesh, Material[] materials)> pieces = new Dictionary<string, (Mesh, Material[])>();
        private int statusSlot;
        private static Color C(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

        internal void Init(RoomKit kit)
        {
            H = kit.WallHeight;
            med = kit.Id == MercyValeKit.Id;
            rail = kit.Id == HarrowLineKit.Id;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            // The default GUI font shader can draw through the other side of the gate.
            var shader = Resources.Load<Shader>("Shaders/WorldText");
            if (shader && shader.isSupported)
            {
                lettering = new Material(shader) { mainTexture = font.material.mainTexture };
                owned.Add(lettering);
                Font.textureRebuilt += RefreshFont;
            }
            var colors = new[]{"20272E",lab?"485E73":med?"A8CBC4":"514944",lab?"879CA2":med?"E5E9DA":"8F7161",
                lab?"F6A423":med?"158980":"F5B538","A5ABAA","0D151B","F3EFD9",
                rail?"FFB660":med?"CBFFF6":"C5E6FF",lab?"FFB721":med?"63F3D6":"FF943B","A05432","EB1906",med?"166B62":"FFAD24",
                "C73425","D29545","377AB6","212022","228779","95FF72","B8B299",
                rail?"A26035":med?"BF9563":"BC8246",rail?"743D21":med?"9F7549":"996134","D8AA71","59341E","050709"};
            mats = new Material[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                Color tint = C(colors[i]);
                if (i == Dial || i == Void)
                {
                    mats[i] = RuntimeMaterials.CreateLit(tint);
                    mats[i].SetFloat("_Smoothness", .015f);
                }
                else if (i == Backlight || i == Lit || i == Marker || i == Status || i == Label)
                    mats[i] = RuntimeMaterials.CreateEmissive(tint, i == Status ? .93f : i == Backlight ? .53f : 1.36f);
                else
                {
                    mats[i] = SurfaceArt.Material(i >= Pine && i <= Bark ? Surface.Wood : Surface.Metal, tint);
                    if (mats[i] != null) continue;
                    mats[i] = RuntimeMaterials.CreateLit(tint);
                }
                owned.Add(mats[i]);
            }
            lightColor = C(colors[Lit]);
        }

        private void RefreshFont(Font changed)
        {
            if (changed == font && lettering) lettering.mainTexture = font.material.mainTexture;
        }

        private void OnDestroy()
        {
            Font.textureRebuilt -= RefreshFont;
            foreach (var piece in pieces.Values) Destroy(piece.mesh);
            foreach (var m in owned) Destroy(m);
        }

        private MeshRenderer Place(string key, V point, Quaternion rotation, System.Action emit)
        {
            if (!pieces.TryGetValue(key, out var piece))
            {
                vertices.Clear();
                uv.Clear();
                foreach (var list in tris) list.Clear();
                emit();
                var mesh = new Mesh { name = key };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = tris.Count(t => t.Count > 0);
                var used = new List<Material>();
                for (int i = 0; i < tris.Length; i++)
                {
                    if (tris[i].Count == 0) continue;
                    if (i == Status && key == "Door frame") statusSlot = used.Count;
                    mesh.SetTriangles(tris[i], used.Count);
                    used.Add(mats[i]);
                }
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.UploadMeshData(true);
                piece = (mesh, used.ToArray());
                pieces.Add(key, piece);
            }
            var o = new GameObject(key);
            o.transform.SetParent(transform, false);
            o.transform.SetPositionAndRotation(point, rotation);
            o.AddComponent<MeshFilter>().sharedMesh = piece.mesh;
            var renderer = o.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = piece.materials;
            return renderer;
        }

        internal void Frame(V point, V forward, int sector, SectorDoor door, bool corner)
        {
            var renderer = Place("Door frame", point, Quaternion.LookRotation(forward), BuildPortal);
            var root = renderer.transform;
            if (!corner) Place("Vent header", point, root.rotation, Header);
            // Perpendicular openings can share a corner. Keep their outer housings apart.
            if (corner) root.localScale = new V(1, 1, .51f);
            float top = med ? 3.53f : rail ? 3.76f : 3.64f;
            Text(root, (sector + 1).ToString("00"), -.96f, top - .21f, -.66f, .217f, med ? White : Black);
            Text(root, lab ? "CINDER RIDGE" : med ? "MERCY VALE" : "HARROW LINE", .227f, top - .213f, -.646f, .15f);
            if (door != null)
            {
                door.BindFrame(renderer, statusSlot);
                LightAt(root, new V(0, 2.34f, -2.07f), rail ? 4.3f : 3.3f, 4.4f, lightColor);
                if (rail) LightAt(root, new V(0, 3.47f, -1.71f), 1.21f, 2.32f, C("FFC285"));
            }
            else SectorDoor.SetFrameLamp(renderer, statusSlot, SectorDoor.ClearLamp);
        }

        internal void Support(V point, V forward)
        {
            var r = Place("Corridor support", point, Quaternion.LookRotation(forward), Rib);
            LightAt(r.transform, new V(0, H - 1.32f, 0), 2.1f, 4.6f, lightColor);
        }

        internal void Wall(V point, V outward, int bay, bool sign, bool upper)
        {
            // Each module's local +X is its solid wall. Rotate instead of mirroring the lettering.
            var rotation = Quaternion.LookRotation(V.Cross(outward, V.up));
            var r = Place("Corridor wall" + (sign ? " sign" : "") + (upper ? " upper" : ""), point, rotation, () => Bay(sign, upper));
            if (sign) Text(r.transform, lab ? "CONTAINMENT" : (med ? "WARD" : "SERVICE") + "  /  " + (bay + 1).ToString("00"), 1.556f, 2.243f, 0, .122f, White, 90);
        }

        void Text(Transform root, string words, float x, float y, float z, float height, int color = White, float yaw = 0)
        {
            if (!lettering) return;
            var o = new GameObject(words); o.transform.SetParent(root, false);
            o.transform.localPosition = new V(x, y, z); o.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var t = o.AddComponent<TextMesh>(); t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center;
            t.font = font;
            t.GetComponent<MeshRenderer>().sharedMaterial = lettering;
            t.fontSize = 96; t.fontStyle = FontStyle.Bold; t.text = words; t.characterSize = height * .14f;
            t.color = color == White ? C("EFF8E9") : color == Paint ? C(med ? "45DDCC" : "FFB62C") : C("19272B");
        }
        void LightAt(Transform root, V p, float power, float range, Color tint)
        {
            var o = new GameObject("Recessed lamp"); o.transform.SetParent(root, false); o.transform.localPosition = p;
            var l = o.AddComponent<Light>(); l.type = LightType.Point; l.color = tint; l.range = range; l.intensity = power; l.shadows = LightShadows.None;
        }
    }
}
