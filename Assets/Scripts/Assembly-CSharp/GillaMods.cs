using System.Collections.Generic;
using Fusion;
using UnityEngine;
using Rig = GorillaLocomotion.Player;

// Mods, seen by the room
public class GillaMods : MonoBehaviour
{
    public enum Do : byte { Launch, Move, Size, Monster, Knock, Gravity, Lobby, Freeze, Paint }

    public enum Fx : byte { Confetti, Firework }

    public enum Gun { None, Spawn, Delete, Launch, Teleport, BlackHole, Dynamite, Confetti, Grow, Shrink, Freeze, Paint, Monster, Bring }

    public sealed class Thing
    {
        public string name;
        public GameObject prefab;
        public MonsterCatalog.Entry monster;
        public int number;
        private float wide;

        public float Wide
        {
            get
            {
                if (wide > 0f) return wide;
                wide = 0.12f;
                if (monster != null) return wide = 0.8f;
                foreach (MeshFilter f in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f.sharedMesh != null) wide = Mathf.Max(wide, Vector3.Scale(f.sharedMesh.bounds.extents, f.transform.lossyScale).magnitude);
                }
                return wide = Mathf.Min(wide, 2f);
            }
        }
    }

    private const int Solid = -1797;
    private const int MostMine = 120;
    private const float GunReach = 120f;

    public static GillaMods Me { get; private set; }
    public static bool Firing;

    public readonly List<Thing> things = new List<Thing>();
    public Thing picked;
    public Gun gun;
    public bool rapid;
    public bool rain;
    public bool halo;
    public bool rainbow;
    public bool pulse;
    public bool everyone = true;
    public PlayerRef target;
    public float orbitWide = 2f;
    public float orbitFast = 1.5f;
    public int spawnMany = 1;

    private static Vector3 homeGravity;
    private static bool gravityKept;
    private static float frozenTill;
    private static Vector3 frozenAt;

    private readonly List<NetworkObject> mine = new List<NetworkObject>();
    private readonly List<GameObject> mineHere = new List<GameObject>();
    private readonly List<(NetworkObject thing, Vector3 push, bool drop, float till)> asked = new List<(NetworkObject, Vector3, bool, float)>();
    private readonly List<Rigidbody> ring = new List<Rigidbody>();
    private bool orbit;
    private bool fast;
    private bool jumpy;
    private float jumpWas;
    private float jumpMostWas;
    private float stepWas;
    private bool kept;
    private float nextShot;
    private float nextRain;
    private float nextTint;
    private float turn;
    private bool wasFiring;
    private string said = "";
    private float saidTill;
    private LineRenderer beam;
    private Transform dot;
    private Material glow;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        Me = null;
        gravityKept = false;
        frozenTill = 0f;
        if (!GillaModMenu.Wanted)
        {
            new GameObject("GillaFreeze").AddComponent<GillaFreeze>();
            return;
        }
        GameObject go = new GameObject("GillaMods");
        DontDestroyOnLoad(go);
        Me = go.AddComponent<GillaMods>();
    }

    public string Said { get { return Time.unscaledTime < saidTill ? said : ""; } }

    public void Say(string words)
    {
        said = words;
        saidTill = Time.unscaledTime + 2.5f;
    }

    private static Transform Head
    {
        get { return NetworkBootstrap.Instance != null ? NetworkBootstrap.Instance.head : null; }
    }

    private static NetworkRunner Net
    {
        get
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            return boot != null && !boot.Joining && boot.Runner != null && boot.Runner.IsRunning ? boot.Runner : null;
        }
    }

    // ---- what others send you ----

    public static void Got(Do what, Vector3 with)
    {
        Rig rig = Rig.Instance;
        MonsterPlayer body = MonsterPlayer.Local;
        KillCam cam = KillCam.Local;
#if GILLA_MODTEST
        Debug.Log("[ModTest] got " + what + " " + with + " kinematic " + (rig != null && rig.GetComponent<Rigidbody>().isKinematic) + " busy " + (cam != null && cam.Busy) + " monster " + MonsterPlayer.Current);
        if (Me != null) Me.StartCoroutine(Me.TestWatch(what));
#endif
        switch (what)
        {
            case Do.Launch:
                Rigidbody rb = rig != null ? rig.GetComponent<Rigidbody>() : null;
                if (rb != null && !rb.isKinematic && (cam == null || !cam.Busy)) rig.Launch(Vector3.ClampMagnitude(with, 40f), 0.6f);
                break;
            case Do.Move:
                MoveTo(with);
                break;
            case Do.Size:
                if (body != null) body.SetApeSize(with.x, false);
                break;
            case Do.Monster:
                if (body != null && (cam == null || !cam.Busy) && (with.x < 1f || MonsterCatalog.Of((int)with.x) != null)) body.Become((int)with.x);
                break;
            case Do.Knock:
                if (cam != null) cam.KnockDown(Vector3.ClampMagnitude(with, 12f), 2f);
                break;
            case Do.Gravity:
                SetGravity(with.x);
                break;
            case Do.Lobby:
                NetworkBootstrap boot = NetworkBootstrap.Instance;
                if (boot == null || with.x < 0f || with.x > 3f) break;
                NetworkBootstrap.Lobby to = (NetworkBootstrap.Lobby)(int)with.x;
                if (MonsterPlayer.IsMonster && body != null) body.Become(0);
                if (GillaModeButton.Arrival(to, out Transform door) && door != null) GillaTeleport.To(door.position, door.forward);
                else if (to == NetworkBootstrap.Lobby.Regular && cam != null) cam.SendHome();
                boot.JoinLobby(to, ((int)with.y).ToString());
                break;
            case Do.Freeze:
                if (rig == null) break;
                frozenTill = Time.time + Mathf.Clamp(with.x, 0f, 10f);
                frozenAt = rig.transform.position;
                break;
            case Do.Paint:
                ApeColor fur = NetworkBootstrap.Instance != null ? NetworkBootstrap.Instance.localColor : null;
                if (fur != null) fur.SetColor(new Color(Mathf.Clamp01(with.x), Mathf.Clamp01(with.y), Mathf.Clamp01(with.z)));
                break;
        }
    }

    public static void Show(Fx what, Vector3 at)
    {
        if (what == Fx.Confetti) ModMenu.Burst(at, 160, 4.5f, 0.05f, 2.6f, 0.7f);
        else ModMenu.Burst(at, 220, 7f, 0.07f, 1.9f, 0.35f);
    }

    public static void HoldStill()
    {
        Rig rig = Rig.Instance;
        if (Time.time >= frozenTill || rig == null || !rig.TryGetComponent(out Rigidbody rb) || rb.isKinematic) return;
        rb.linearVelocity = Vector3.zero;
        rb.position = frozenAt;
    }

    private static void SetGravity(float scale)
    {
        if (!gravityKept)
        {
            homeGravity = Physics.gravity;
            gravityKept = true;
        }
        Physics.gravity = homeGravity * Mathf.Clamp(scale, -1f, 3f);
    }

    // Eyes end up there
    private static void MoveTo(Vector3 eyes)
    {
        Rig rig = Rig.Instance;
        Transform head = Head;
        if (rig == null || head == null || (KillCam.Local != null && KillCam.Local.Busy)) return;
        rig.transform.position += eyes - head.position;
        Rigidbody rb = rig.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.position = rig.transform.position;
            if (!rb.isKinematic) rb.linearVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();
        rig.InitializeValues();
    }

    // ---- players ----

    public List<NetworkApe> Others()
    {
        List<NetworkApe> list = new List<NetworkApe>();
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape != null && !ape.IsLocal && ape.head != null && ape.Object != null && ape.Object.IsValid) list.Add(ape);
        }
        return list;
    }

    public static string NameOf(NetworkApe ape)
    {
        return string.IsNullOrEmpty(ape.PlayerName) ? "PLAYER " + ape.Object.StateAuthority.PlayerId : ape.PlayerName;
    }

    public NetworkApe Target
    {
        get
        {
            foreach (NetworkApe ape in Others()) if (ape.Object.StateAuthority == target) return ape;
            return null;
        }
    }

    private List<NetworkApe> Chosen()
    {
        if (everyone) return Others();
        List<NetworkApe> list = new List<NetworkApe>();
        if (Target != null) list.Add(Target);
        return list;
    }

    public void Tell(Do what, Vector3 with, string words)
    {
        List<NetworkApe> list = Chosen();
        if (list.Count == 0)
        {
            Say(everyone ? "Nobody else is here" : "Pick a player first");
            return;
        }
        foreach (NetworkApe ape in list) ape.RPC_Mod((byte)what, with);
        Say(words + (list.Count == 1 ? " " + NameOf(list[0]) : " " + list.Count + " players"));
    }

    public void Bring()
    {
        Transform head = Head;
        if (head == null) return;
        Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        Tell(Do.Move, head.position + flat * 1.2f, "Brought");
    }

    public void GoTo()
    {
        NetworkApe ape = Target;
        if (ape == null) { Say("Pick a player first"); return; }
        MoveTo(ape.head.position - Vector3.ProjectOnPlane(ape.head.forward, Vector3.up).normalized);
        Say("At " + NameOf(ape));
    }

    public void MoveRoom(NetworkBootstrap.Lobby kind)
    {
        int code = Random.Range(1000, 10000);
        foreach (NetworkApe ape in Others()) ape.RPC_Mod((byte)Do.Lobby, new Vector3((int)kind, code, 0f));
        StartCoroutine(Follow(kind, code));
        Say("Moving everyone to " + kind);
    }

    private System.Collections.IEnumerator Follow(NetworkBootstrap.Lobby kind, int code)
    {
        yield return new WaitForSeconds(0.5f);
        Got(Do.Lobby, new Vector3((int)kind, code, 0f));
    }

    public void ShowAll(Fx what, Vector3 at)
    {
        NetworkApe me = NetworkApe.Local;
        if (me != null && me.Object != null && me.Object.IsValid) me.RPC_ModShow((byte)what, at);
        else Show(what, at);
    }

    public void Party(Fx what)
    {
        Transform head = Head;
        if (head == null) return;
        ShowAll(what, head.position + Vector3.up * (what == Fx.Firework ? 2.5f : 0.5f));
        foreach (NetworkApe ape in Others()) ShowAll(what, ape.head.position + Vector3.up * (what == Fx.Firework ? 2.5f : 0.5f));
    }

    // ---- game modes ----

    public void Panel(byte what, byte value, string words)
    {
        GillaModeRound round = GillaModeRound.Current;
        if (round == null || !round.Live)
        {
            Say("Only in a Be the Monster room");
            return;
        }
        round.RPC_Panel(GillaModeRound.AskForce, 1, PlayerRef.None);
        round.RPC_Panel(what, value, PlayerRef.None);
        Say(words);
    }

    public void PickMonster(PlayerRef who, string words)
    {
        GillaModeRound round = GillaModeRound.Current;
        if (round == null || !round.Live)
        {
            Say("Only in a Be the Monster room");
            return;
        }
        round.RPC_Panel(GillaModeRound.AskForce, 1, PlayerRef.None);
        round.RPC_Panel(GillaModeRound.AskDraw, 0, PlayerRef.None);
        round.RPC_Panel(GillaModeRound.AskPick, 1, who);
        Say(words);
    }

    public void PickMe()
    {
        if (Net != null) PickMonster(Net.LocalPlayer, "You're the next monster");
        else Say("Join a room first");
    }

    // ---- spawning ----

    private void Fill()
    {
        GillaSpawnables s = GillaSpawnables.Get();
        if (s != null)
        {
            Add("Dynamite", s.dynamite);
            Add("Egg", s.egg);
            Add("Bear trap", s.bearTrap);
            Add("Dummy", s.dummy);
            foreach (GameObject p in s.sandboxProps) if (p != null) Add(Nice(p.name), p);
            Add("Pickaxe", s.pickaxe);
            Add("Wood pickaxe", s.woodPickaxe);
            Add("Metal pickaxe", s.metalPickaxe);
            Add("Obsidian pickaxe", s.obsidianPickaxe);
            Add("Monster pick", s.monsterPick);
            Add("Backpack", s.backpack);
            Add("Tactical backpack", s.tacticalBackpack);
            Add("Tablet", s.tablet);
        }
        MonsterCatalog all = MonsterCatalog.Get();
        for (int i = 0; all != null && i < all.monsters.Length; i++)
        {
            MonsterCatalog.Entry e = all.monsters[i];
            if (e == null || e.prefab == null) continue;
            string name = string.IsNullOrEmpty(e.label) ? e.name : e.label;
            things.Add(new Thing { name = name, prefab = e.prefab, monster = e, number = i + 1 });
        }
        if (things.Count > 0) picked = things[0];
    }

    private void Add(string name, GameObject prefab)
    {
        if (prefab != null) things.Add(new Thing { name = name, prefab = prefab });
    }

    private static string Nice(string name)
    {
        name = name.Replace("Gilla_Sandbox", "").Replace("Gilla_Prop_", "").Replace("_", " ");
        string words = "";
        foreach (char c in name) words += char.IsUpper(c) && words.Length > 0 ? " " + char.ToLowerInvariant(c) : c.ToString();
        return words;
    }

    public GameObject Put(Thing thing, Vector3 at, Quaternion facing)
    {
        if (thing == null || thing.prefab == null) return null;
        GameObject made;
        NetworkRunner net = Net;
        if (net != null)
        {
            if (!thing.prefab.TryGetComponent(out NetworkObject o)) return null;
            NetworkObject there = net.Spawn(o, at, facing, net.LocalPlayer, (r, n) =>
            {
                if (!n.TryGetComponent(out GillaSandboxProp prop)) return;
                prop.Extra = true;
                prop.Spawner = r.LocalPlayer;
            }, NetworkSpawnFlags.SharedModeStateAuthLocalPlayer);
            if (there == null) return null;
            mine.Add(there);
            made = there.gameObject;
        }
        else
        {
            if (NetworkBootstrap.Instance != null && NetworkBootstrap.Instance.Joining) return null;
            made = Instantiate(thing.prefab, at, facing);
            made.name = thing.prefab.name;
            mineHere.Add(made);
        }
        mine.RemoveAll(o => o == null || !o.IsValid);
        while (mine.Count > MostMine)
        {
            Drop(mine[0]);
            mine.RemoveAt(0);
        }
        return made;
    }

    public void SpawnFront()
    {
        Transform head = Head;
        if (head == null || picked == null) return;
        Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        float wide = picked.Wide;
        float far = 1.2f + wide * (spawnMany > 1 ? 3f + Mathf.Sqrt(spawnMany) : 1.5f);
        if (Physics.Raycast(head.position, flat, out RaycastHit wall, far, Solid, QueryTriggerInteraction.Ignore)) far = Mathf.Max(0.8f, wall.distance - wide);
        Vector3 at = head.position + flat * far;
        for (int i = 0; i < spawnMany; i++) Put(picked, Ground(picked, at + Spread(i, wide)), Quaternion.LookRotation(-flat));
        Say("Spawned " + (spawnMany > 1 ? spawnMany + " x " : "") + picked.name);
    }

    private static Vector3 Spread(int i, float wide)
    {
        if (i == 0) return Vector3.zero;
        float a = i * 2.4f;
        float far = Mathf.Max(0.3f, wide * 1.9f) * Mathf.Sqrt(i);
        return new Vector3(Mathf.Cos(a) * far, wide * 0.4f, Mathf.Sin(a) * far);
    }

    private static Vector3 Ground(Thing thing, Vector3 at)
    {
        bool stands = thing.monster != null || thing.name == "Dummy";
        if (stands && Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out RaycastHit floor, 8f, Solid, QueryTriggerInteraction.Ignore)) return floor.point + Vector3.up * 0.02f;
        return at;
    }

    public void ClearMine()
    {
        int n = 0;
        foreach (NetworkObject o in mine) if (o != null && o.IsValid) { Drop(o); n++; }
        foreach (GameObject g in mineHere) if (g != null) { Destroy(g); n++; }
        mine.Clear();
        mineHere.Clear();
        SetHalo(false);
        Say(n > 0 ? "Removed " + n + " things" : "Nothing of yours to remove");
    }

    public void ClearMonsters()
    {
        int n = 0;
        foreach (MonsterBrain m in FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None))
        {
            NetworkObject o = m.GetComponent<NetworkObject>();
            if (o != null && o.IsValid) Drop(o);
            else Destroy(m.gameObject);
            n++;
        }
        Say(n > 0 ? "Removed " + n + " monsters" : "No monsters here");
    }

    private void Drop(NetworkObject o)
    {
        if (o == null || !o.IsValid || o.Runner == null) return;
        if (o.HasStateAuthority)
        {
            o.Runner.Despawn(o);
            return;
        }
        o.RequestStateAuthority();
        asked.Add((o, Vector3.zero, true, Time.time + 2f));
    }

    private void Push(NetworkObject o, Vector3 way)
    {
        if (o == null || !o.IsValid) return;
        if (o.HasStateAuthority)
        {
            if (o.TryGetComponent(out Rigidbody rb) && !rb.isKinematic) rb.linearVelocity = way;
            return;
        }
        o.RequestStateAuthority();
        asked.Add((o, way, false, Time.time + 2f));
    }

    private void Asked()
    {
        for (int i = asked.Count - 1; i >= 0; i--)
        {
            var a = asked[i];
            bool gone = a.thing == null || !a.thing.IsValid || Time.time > a.till;
            if (!gone && !a.thing.HasStateAuthority) continue;
            asked.RemoveAt(i);
            if (gone) continue;
            if (a.drop) a.thing.Runner.Despawn(a.thing);
            else Push(a.thing, a.push);
        }
    }

    // ---- guns ----

    public static string GunName(Gun g)
    {
        switch (g)
        {
            case Gun.BlackHole: return "Black hole";
            case Gun.Monster: return "Turn to monster";
            case Gun.None: return "Off";
            default: return g.ToString();
        }
    }

    private void Shoot()
    {
        bool on = gun != Gun.None && Head != null && Camera.main != null;
        if (!on)
        {
            if (beam != null) beam.gameObject.SetActive(false);
            wasFiring = Firing;
            return;
        }
        Camera cam = Camera.main;
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        bool hit = Physics.Raycast(ray, out RaycastHit at, GunReach, Solid, QueryTriggerInteraction.Ignore);
        Vector3 point = hit ? at.point : ray.GetPoint(30f);
        NetworkApe ape = Along(ray, hit ? at.distance : GunReach);
        if (ape != null) point = ape.head.position;
        Beam(point, ape != null);
        bool fire = Firing && (!wasFiring || (rapid && Time.time >= nextShot));
        wasFiring = Firing;
        if (!fire) return;
        nextShot = Time.time + (gun == Gun.Spawn || gun == Gun.Dynamite || gun == Gun.BlackHole ? 0.15f : 0.1f);
        Fire(ray, hit, at, point, ape);
    }

    // The ape looked at
    private NetworkApe Along(Ray ray, float most)
    {
        NetworkApe best = null;
        foreach (NetworkApe ape in Others())
        {
            Vector3 to = ape.head.position - Vector3.up * 0.25f - ray.origin;
            float far = Vector3.Dot(to, ray.direction);
            if (far < 0.3f || far > most + 0.5f) continue;
            float size = Mathf.Max(0.5f, ape.SizeNow);
            if ((to - ray.direction * far).magnitude > 0.45f * size + far * 0.02f) continue;
            most = far;
            best = ape;
        }
        return best;
    }

    private void Fire(Ray ray, bool hit, RaycastHit at, Vector3 point, NetworkApe ape)
    {
        NetworkObject thing = hit ? at.collider.GetComponentInParent<NetworkObject>() : null;
        if (thing != null && !Movable(thing)) thing = null;
        switch (gun)
        {
            case Gun.Spawn:
                if (picked == null) return;
                Vector3 out1 = hit ? at.normal : -ray.direction;
                Vector3 flat = Vector3.ProjectOnPlane(-ray.direction, Vector3.up);
                Quaternion face = flat.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flat) : Quaternion.identity;
                for (int i = 0; i < spawnMany; i++) Put(picked, Ground(picked, point + out1 * (picked.Wide + 0.05f) + Spread(i, picked.Wide)), face);
                break;
            case Gun.Dynamite:
                Thing stick = things.Find(t => t.name == "Dynamite");
                GameObject lit = Put(stick, point + (hit ? at.normal : Vector3.up) * 0.2f, Quaternion.identity);
                if (lit != null && lit.TryGetComponent(out GillaDynamite d)) d.LightNow();
                break;
            case Gun.Delete:
                if (thing != null) Drop(thing);
                else if (hit && Net == null && mineHere.Remove(at.collider.transform.root.gameObject)) Destroy(at.collider.transform.root.gameObject);
                break;
            case Gun.Launch:
                Vector3 way = (ray.direction + Vector3.up * 0.6f).normalized * 16f;
                if (ape != null) ape.RPC_Mod((byte)Do.Launch, way);
                else if (thing != null) Push(thing, way);
                break;
            case Gun.Teleport:
                MoveTo(point + (hit ? at.normal * 0.5f : Vector3.zero) + Vector3.up * 0.7f);
                break;
            case Gun.BlackHole:
                NetworkApe me = NetworkApe.Local;
                Vector3 hole = point + (hit ? at.normal : Vector3.up) * 0.8f;
                if (me != null && me.Object != null && me.Object.IsValid) me.RPC_BlackHoleOpen(hole);
                else PocketBlackHole.Open(null, hole);
                break;
            case Gun.Confetti:
                ShowAll(Fx.Confetti, point);
                break;
            case Gun.Grow:
                if (ape != null) ape.RPC_Mod((byte)Do.Size, new Vector3(Mathf.Min(3f, ape.SizeNow * 1.25f), 0f, 0f));
                break;
            case Gun.Shrink:
                if (ape != null) ape.RPC_Mod((byte)Do.Size, new Vector3(Mathf.Max(0.1f, ape.SizeNow * 0.8f), 0f, 0f));
                break;
            case Gun.Freeze:
                if (ape != null) ape.RPC_Mod((byte)Do.Freeze, new Vector3(3f, 0f, 0f));
                break;
            case Gun.Paint:
                Color c = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.4f, 1f), 0.85f, 1f);
                if (ape != null) ape.RPC_Mod((byte)Do.Paint, new Vector3(c.r, c.g, c.b));
                break;
            case Gun.Monster:
                Thing m = picked != null && picked.monster != null ? picked : things.Find(t => t.monster != null);
                if (ape != null && m != null) ape.RPC_Mod((byte)Do.Monster, new Vector3(m.number, 0f, 0f));
                break;
            case Gun.Bring:
                if (ape != null) ape.RPC_Mod((byte)Do.Move, Head.position + Vector3.ProjectOnPlane(Head.forward, Vector3.up).normalized * 1.2f);
                else if (thing != null) Push(thing, (Head.position - thing.transform.position) * 2f + Vector3.up * 3f);
                break;
        }
    }

    private static bool Movable(NetworkObject o)
    {
        return o.TryGetComponent(out GillaItem _) || o.TryGetComponent(out GillaSandboxProp _) || o.TryGetComponent(out GillaDummy _) || o.TryGetComponent(out MonsterBrain _);
    }

    private void Beam(Vector3 to, bool onPlayer)
    {
        if (beam == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) return;
            glow = new Material(s);
            beam = new GameObject("GillaMods Beam").AddComponent<LineRenderer>();
            DontDestroyOnLoad(beam.gameObject);
            beam.sharedMaterial = glow;
            beam.positionCount = 2;
            beam.numCapVertices = 4;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ball.GetComponent<Collider>());
            ball.GetComponent<Renderer>().sharedMaterial = glow;
            dot = ball.transform;
            dot.SetParent(beam.transform, true);
        }
        beam.gameObject.SetActive(true);
        Transform hand = NetworkBootstrap.Instance.rightHand;
        Vector3 from = hand != null ? hand.position : Head.position + Head.right * 0.2f - Vector3.up * 0.2f;
        Color c = Firing ? new Color(0.35f, 1f, 0.5f) : onPlayer ? new Color(1f, 0.35f, 0.45f) : GillaModMenu.Accent;
        glow.SetColor("_BaseColor", c);
        beam.SetPosition(0, from);
        beam.SetPosition(1, to);
        beam.widthMultiplier = Firing ? 0.022f : 0.01f;
        dot.position = to;
        dot.localScale = Vector3.one * Mathf.Clamp((to - Head.position).magnitude * 0.02f, 0.04f, 0.5f) * (1f + 0.25f * Mathf.Sin(Time.time * 9f));
    }

    // ---- you ----

    public bool Flying { get { return GorillaSim.FlyingOrNoclip && !orbit; } }

    public void SetFly(bool on)
    {
        if (GorillaSim.Me == null) return;
        if (orbit) SetOrbit(false);
        GorillaSim.Me.SetFly(on);
        Say(on ? "Stick flies where you look" : "Flying off");
    }

    public bool Orbiting { get { return orbit; } }

    public void SetOrbit(bool on)
    {
        if (on && Target == null)
        {
            Say("Pick a player first");
            return;
        }
        if (orbit == on || GorillaSim.Me == null) return;
        orbit = on;
        GorillaSim.Me.SetFly(on);
        Say(on ? "Orbiting " + NameOf(Target) : "Orbit off");
    }

    public bool Fast { get { return fast; } set { fast = value; Legs(); } }

    public bool Jumpy { get { return jumpy; } set { jumpy = value; Legs(); } }

    private void Legs()
    {
        Rig rig = Rig.Instance;
        GorillaSim sim = GorillaSim.Me;
        if (rig == null || sim == null) return;
        if (!kept)
        {
            jumpWas = rig.jumpMultiplier;
            jumpMostWas = rig.maxJumpSpeed;
            stepWas = sim.stepSpeed;
            kept = true;
        }
        float k = (fast ? 1.6f : 1f) * (jumpy ? 2f : 1f);
        rig.jumpMultiplier = jumpWas * k;
        rig.maxJumpSpeed = jumpMostWas * k;
        sim.stepSpeed = stepWas * (fast ? 1.8f : 1f);
    }

    public void SetSize(float size)
    {
        pulse = false;
        Got(Do.Size, new Vector3(size, 0f, 0f));
        Say("Size " + size.ToString("0.##") + "x");
    }

    public void MyGravity(float scale)
    {
        Got(Do.Gravity, new Vector3(scale, 0f, 0f));
        Say(scale == 1f ? "Normal gravity" : "Gravity " + scale.ToString("0.##") + "x");
    }

    public void SetHalo(bool on)
    {
        if (halo == on) return;
        halo = on;
        foreach (Rigidbody rb in ring)
        {
            if (rb == null) continue;
            NetworkObject o = rb.GetComponent<NetworkObject>();
            mine.Remove(o);
            if (o != null && o.IsValid) Drop(o);
            else Destroy(rb.gameObject);
        }
        ring.Clear();
        Thing prop = picked != null && picked.monster == null ? picked : things.Count > 0 ? things[0] : null;
        for (int i = 0; on && i < 8; i++)
        {
            GameObject g = Put(prop, Around(i, 8), Quaternion.identity);
            if (g != null && g.TryGetComponent(out Rigidbody rb)) ring.Add(rb);
        }
        if (on) Say(ring.Count + " x " + (prop != null ? prop.name : "?") + " around you");
    }

    private Vector3 Around(int i, int of)
    {
        float a = Time.time * 1.6f + i * Mathf.PI * 2f / of;
        Vector3 middle = Head != null ? Head.position : Vector3.zero;
        return middle + new Vector3(Mathf.Cos(a) * 1.6f, 0.25f * Mathf.Sin(a * 2f), Mathf.Sin(a) * 1.6f);
    }

    public void AllOff()
    {
        gun = Gun.None;
        rapid = rain = rainbow = false;
        if (pulse) SetSize(1f);
        SetHalo(false);
        SetOrbit(false);
        if (GorillaSim.Me != null) GorillaSim.Me.SetFly(false);
        fast = jumpy = false;
        Legs();
        MyGravity(1f);
        Got(Do.Size, Vector3.right);
        Say("Everything's off");
    }

#if GILLA_MODTEST
    // Two browsers use this
    public void Test(string line)
    {
        string[] p = line.Split(' ');
        float n = p.Length > 1 && float.TryParse(p[1], out float v) ? v : 0f;
        List<NetworkApe> others = Others();
        if (others.Count > 0 && target.IsNone) target = others[0].Object.StateAuthority;
        switch (p[0])
        {
            case "spawn": picked = things.Find(t => t.name.ToLowerInvariant() == line.Substring(6)); SpawnFront(); break;
            case "launch": Tell(Do.Launch, Vector3.up * n, "Launched"); break;
            case "size": Tell(Do.Size, Vector3.right * n, "Sized"); break;
            case "mysize": SetSize(n); break;
            case "bring": Bring(); break;
            case "paint": Tell(Do.Paint, new Vector3(1f, 0f, 0f), "Painted"); break;
            case "orbit": SetOrbit(n > 0f); break;
            case "room": MoveRoom((NetworkBootstrap.Lobby)(int)n); break;
            case "mode": Panel(GillaModeRound.AskMode, (byte)n, "Mode"); break;
            case "start": Panel(GillaModeRound.AskStart, 1, "Start"); break;
            case "clear": ClearMine(); break;
            case "party": Party(Fx.Confetti); break;
            case "tell": Tell((Do)(int)n, new Vector3(float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4])), "Told"); break;
            case "end": Panel(GillaModeRound.AskEnd, (byte)n, "End"); break;
            case "me": PickMe(); break;
            case "shoot": StartCoroutine(TestShot((Gun)(int)n)); break;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        GillaModeRound round = GillaModeRound.Current;
        Rig rig = Rig.Instance;
        Color fur = boot.localColor != null ? boot.localColor.furColor : Color.clear;
        Dictionary<string, int> kinds = new Dictionary<string, int>();
        foreach (GillaItem i in GillaItem.All) kinds[i.name] = kinds.TryGetValue(i.name, out int c) ? c + 1 : 1;
        string items = "";
        foreach (var k in kinds) items += k.Key + "=" + k.Value + ",";
        KillCam cam = KillCam.Local;
        Debug.Log("[ModTest] " + line + " | room " + boot.RoomLabel + " kind " + boot.Kind + " others " + others.Count
            + " | props " + GillaSandboxProp.All.Count + " items " + GillaItem.All.Count + " dummies " + GillaDummy.All.Count + " monsters " + MonsterBrain.All.Count
            + " | me " + (rig != null ? rig.transform.position.ToString("0.0") : "?") + " size " + MonsterPlayer.ApeSize.ToString("0.00") + " fur " + fur.ToString()
            + (others.Count > 0 ? " | them " + others[0].head.position.ToString("0.0") + " size " + others[0].SizeNow.ToString("0.00") : "")
            + " | round " + (round != null && round.Live ? round.Phase + " mode " + round.Mode + " next " + round.NextMode : "none")
            + " master " + (boot.Runner != null && boot.Runner.IsRunning && boot.Runner.IsSharedModeMasterClient) + " settled " + boot.Settled + " current " + (round != null)
            + " vote " + (GillaMapVote.Instance != null && GillaMapVote.Instance.isActiveAndEnabled) + " monster " + MonsterPlayer.Current + " down " + (cam != null && cam.Busy)
            + " gravity " + Physics.gravity.y.ToString("0.0") + " fps " + (1f / Time.smoothDeltaTime).ToString("0") + " | " + items + " | " + Said);
    }

    private System.Collections.IEnumerator TestWatch(Do what)
    {
        string path = "";
        bool down = false;
        for (float till = Time.time + 2.5f; Time.time < till;)
        {
            yield return null;
            down |= KillCam.Local != null && KillCam.Local.Knocked;
            if (Rig.Instance != null) path += Rig.Instance.transform.position.y.ToString("0.0") + " ";
        }
        Debug.Log("[ModTest] after " + what + " heights " + path + "knocked " + down);
    }

    private System.Collections.IEnumerator TestShot(Gun g)
    {
        gun = g;
        Firing = false;
        yield return null;
        Firing = true;
        yield return null;
        yield return null;
        Firing = false;
        gun = Gun.None;
    }
#endif

    private void Update()
    {
        if (things.Count == 0) Fill();
        Asked();
        Shoot();
        if (rain && picked != null && Head != null && Time.time >= nextRain)
        {
            nextRain = Time.time + 0.35f;
            List<NetworkApe> on = Chosen();
            Vector3 over = on.Count > 0 ? on[Random.Range(0, on.Count)].head.position : Head.position;
            Vector2 off = Random.insideUnitCircle * 3f;
            if (Physics.Raycast(over, Vector3.up, out RaycastHit roof, 6f, Solid, QueryTriggerInteraction.Ignore)) over.y = roof.point.y - 0.6f;
            else over.y += 5f;
            Put(picked, over + new Vector3(off.x, 0f, off.y), Random.rotation);
        }
        if (rainbow && Time.time >= nextTint)
        {
            nextTint = Time.time + 0.1f;
            Color c = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.35f, 1f), 0.85f, 1f);
            Got(Do.Paint, new Vector3(c.r, c.g, c.b));
        }
        if (pulse) Got(Do.Size, new Vector3(1f + 0.6f * Mathf.Sin(Time.time * 3f), 0f, 0f));
    }

    private void FixedUpdate()
    {
        Rig rig = Rig.Instance;
        if (rig == null) return;
        HoldStill();
        for (int i = 0; i < ring.Count; i++)
        {
            Rigidbody r = ring[i];
            if (r == null) continue;
            Vector3 to = Around(i, ring.Count);
            if (r.isKinematic) r.MovePosition(to);
            else r.linearVelocity = Vector3.ClampMagnitude((to - r.position) / Time.fixedDeltaTime * 0.5f, 30f);
        }
        if (!orbit) return;
        NetworkApe ape = Target;
        Transform head = Head;
        if (ape == null || head == null)
        {
            SetOrbit(false);
            return;
        }
        turn += Time.fixedDeltaTime * orbitFast * 2f;
        Vector3 at = ape.head.position + new Vector3(Mathf.Cos(turn) * orbitWide, 0.3f, Mathf.Sin(turn) * orbitWide);
        rig.transform.position += at - head.position;
        if (rig.TryGetComponent(out Rigidbody mineBody)) mineBody.position = rig.transform.position;
    }
}

// Players without the menu
public class GillaFreeze : MonoBehaviour
{
    private void Awake() { DontDestroyOnLoad(gameObject); }

    private void FixedUpdate() { GillaMods.HoldStill(); }
}
