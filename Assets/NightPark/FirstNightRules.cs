using System;
using System.Collections.Generic;

// All deadlines use seconds since midnight on the shift clock.
public sealed class FirstNightRules
{
    private readonly List<int>[] exits;
    private readonly Random random;
    private readonly HashSet<int> damaged = new HashSet<int>();
    public enum Visitor { None, Falcon, Wolf, Elephant }
    public enum ElephantResponse { Hide, Flash, Run }
    public ElephantResponse Response { get; private set; }
    public int ElephantChannel { get; private set; } = -1;
    public Visitor Approaching { get; private set; }
    public int ApproachRoom { get; private set; } = -1;
    private int approachTarget;
    private double nextApproachStep;
    private int visits;
    private double hiddenSince = -1;
    public Visitor Intruder { get; private set; }
    public int IntruderRoom { get; private set; }
    public bool WolfStunned { get; private set; }
    public double IntruderDeadline { get; private set; }
    private double nextVisit = 30;
    public ParkAnimatronicSettings.Profile Settings { get; }
    private readonly List<Visitor> visitors = new();
    public int Failures { get; private set; }
    private int guarded = -1, repairRoom = -1;
    private double nextTerry = 24, nextLarry = 48, leaveAt, repairAt = -1;
    private readonly Func<int, bool> available;
    private readonly int inactiveCamera;
    private double nextKesha = 100, watchingSince = -1;
    public int Kesha { get; private set; } = -1;
    private double searchDeadline;
    public double KeshaDeadline { get; private set; }
    public bool CaughtByKesha { get; private set; }
    private double nextUmi = 65;
    public int Umi { get; private set; } = -1;
    public double UmiAttackAt { get; private set; } = -1;
    public bool CaughtByUmi { get; private set; }
    private bool terryAwake;
    public int Terry { get; private set; }
    public int Larry { get; private set; }
    public bool IsBroken(int room) => damaged.Contains(room);
    public bool CanRepair(int room) => IsBroken(room) && room != guarded;
    public double AttackAt { get; private set; } = -1;
    public bool Caught { get; private set; }
    public bool Repairing => repairAt >= 0;

    private readonly int restaurant, wheel, pirateShip, station;
    public int StartingPost(ParkMascot kind) => kind switch
    {
        ParkMascot.Umi => restaurant,
        ParkMascot.Falcon => wheel,
        ParkMascot.Wolf => pirateShip,
        ParkMascot.Elephant => station,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public FirstNightRules(List<int>[] exits, int circus, int den, int restaurant, int wheel, int pirateShip, int station, Random random, int night = 1, int inactiveCamera = -1, Func<int, bool> available = null, ParkAnimatronicSettings.Profile settings = null)
    {
        this.restaurant = restaurant;
        this.wheel = wheel;
        this.pirateShip = pirateShip;
        this.station = station;
        this.exits = exits;
        this.random = random;
        Settings = settings ?? ParkAnimatronicSettings.Profile.Story(night);
        this.inactiveCamera = inactiveCamera;
        this.available = available;
        nextTerry = Settings.terryStart;
        nextLarry = Settings.larryStart;
        nextUmi = Settings.umiStart;
        nextKesha = Settings.keshaStart;
        nextVisit = Settings.visitStart;
        if (Settings.wolf) visitors.Add(Visitor.Wolf);
        if (Settings.elephant) visitors.Add(Visitor.Elephant);
        if (Settings.falcon) visitors.Add(Visitor.Falcon);
        Terry = Settings.terry ? circus : -1;
        Larry = Settings.larry ? den : -1;
    }

    private bool PassesMovementRoll(ParkMascot kind, double time, ref double nextAttempt)
    {
        if (time < nextAttempt) return false;
        int index = (int)kind;
        int level = Settings.activity != null && index < Settings.activity.Length ? Settings.activity[index] : 10;
        nextAttempt = time + (kind == ParkMascot.Terry ? 4 : 5);
        int roll = random.Next(1, 21);
        bool passed = roll <= level;
#if UNITY_EDITOR
        UnityEngine.Debug.Log($"[D20] {time:0.00}s {kind}: {roll} / AI {level} → {(passed ? "успех" : "пропуск")}");
#endif
        return passed;
    }

    private static ParkMascot VisitorKind(Visitor visitor) =>
        visitor == Visitor.Wolf ? ParkMascot.Wolf : visitor == Visitor.Falcon ? ParkMascot.Falcon : ParkMascot.Elephant;

    private int NextToward(int start, int goal)
    {
        var queue = new Queue<int>();
        var step = new int[exits.Length];
        Array.Fill(step, -1);
        step[start] = start;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int node = queue.Dequeue();
            foreach (int next in exits[node])
            {
                if (step[next] != -1) continue;
                step[next] = node == start ? next : step[node];
                if (next == goal) return step[next];
                queue.Enqueue(next);
            }
        }
        return start;
    }

    public ParkMascot? Occupant(int destination)
    {
        if (destination < 0) return null;
        if (ApproachRoom == destination) return Approaching == Visitor.Elephant ? ParkMascot.Elephant : Approaching == Visitor.Wolf ? ParkMascot.Wolf : ParkMascot.Falcon;
        if (ElephantChannel == destination) return ParkMascot.Elephant;
        if (IntruderRoom == destination && Intruder != Visitor.None)
        {
            if (Intruder == Visitor.Wolf) return ParkMascot.Wolf;
            return Intruder == Visitor.Falcon ? ParkMascot.Falcon : ParkMascot.Elephant;
        }
        if (terryAwake && Terry == destination) return ParkMascot.Terry;
        if (Umi == destination) return ParkMascot.Umi;
        if (Kesha == destination) return ParkMascot.Kesha;
        return null;
    }

    public bool CanDepart(double time) => !Caught && (Intruder == Visitor.None || WolfStunned || (Intruder == Visitor.Elephant && Response == ElephantResponse.Run)) && UmiAttackAt < 0 && (AttackAt < 0 || time < AttackAt);

    public void Depart()
    {
        AttackAt = repairAt = -1;
    }

    public void BeginRepair(double time, int room)
    {
        if (CanRepair(room) && !Repairing && !Caught)
        {
            repairRoom = room;
            repairAt = time + 2;
        }
    }

    public double RepairRemaining(double time) => Math.Max(0, repairAt - time);

    private void TickUmi(double time, int room, bool running, bool hidden)
    {
        if (UmiAttackAt >= 0 && time >= UmiAttackAt)
        {
            CaughtByUmi = !hidden;
            Caught = CaughtByUmi;
            if (Caught) return;
            Umi = -1;
            UmiAttackAt = -1;
            nextUmi = time + random.Next(Settings.umiIntervalMin, Math.Max(Settings.umiIntervalMin, Settings.umiIntervalMax) + 1);
            nextTerry = Math.Max(nextTerry, time + 6);
        }
        if (time < nextUmi || running || Terry == room || AttackAt >= 0) return;
        if (!PassesMovementRoll(ParkMascot.Umi, time, ref nextUmi)) return;
        if (Umi < 0)
        {
            Umi = restaurant;
            nextUmi = time + Settings.umiApproach;
        }
        else
        {
            if (Umi != room && !exits[Umi].Contains(room))
            {
                Umi = NextToward(Umi, room);
                nextUmi = time + Settings.umiApproach;
                return;
            }
            Umi = room;
            UmiAttackAt = nextUmi = time + Settings.umiReaction;
        }
    }

    private void TickKesha(double time, int room, bool running, bool hidden, int feed)
    {
        if (Kesha < 0)
        {
            if (time < nextKesha || running || hidden || room == Terry || AttackAt >= 0 || Umi >= 0) return;
            var channels = new List<int>();
            for (int channel = 0; channel < exits.Length; channel++)
            {
                if (channel == inactiveCamera || available?.Invoke(channel) == false) continue;
                bool repairableHere = damaged.Count >= Settings.outagesForBrokenFeed &&
                    channel == room && CanRepair(channel);
                if (!IsBroken(channel) || repairableHere) channels.Add(channel);
            }
            if (channels.Count == 0 || !PassesMovementRoll(ParkMascot.Kesha, time, ref nextKesha)) return;
            if (Settings.avoidViewedCamera && channels.Count > 1) channels.Remove(feed);
            Kesha = channels[random.Next(channels.Count)];
            searchDeadline = KeshaDeadline = time + Settings.searchSeconds;
        }
        if (room == Terry && !running)
        {
            // The player deliberately entered Terry's room during the search.
            EndKesha(time);
            return;
        }
        if (feed != Kesha || IsBroken(Kesha)) watchingSince = -1;
        else if (watchingSince < 0 && time <= searchDeadline) watchingSince = time;
        if (watchingSince >= 0 && time >= watchingSince + Settings.watchSeconds)
        {
            EndKesha(time);
            return;
        }
        if (watchingSince < 0 && time >= searchDeadline)
        {
            KeshaDeadline = feed == Kesha ? searchDeadline : time;
            Caught = CaughtByKesha = true;
        }
    }

    private void EndKesha(double time)
    {
        Kesha = -1;
        watchingSince = -1;
        nextKesha = time + Settings.keshaInterval;
        nextTerry = Math.Max(nextTerry, time + 7);
        nextUmi = Math.Max(nextUmi, time + 7);
    }

    public void Flash(double time)
    {
        if (Caught || Intruder == Visitor.None || WolfStunned || (Intruder == Visitor.Elephant && Response == ElephantResponse.Run) || time >= IntruderDeadline) return;
        if (Intruder == Visitor.Elephant)
        {
            if (Response == ElephantResponse.Flash) EndVisit(time);
        }
        else if (Intruder == Visitor.Falcon) EndVisit(time);
        else
        {
            WolfStunned = true;
            IntruderDeadline = time + Settings.wolfEscape;
        }
    }

    public void SkipBlockedVisit(double time)
    {
        if (Intruder != Visitor.None) EndVisit(time);
    }

    private void EndVisit(double time)
    {
        Intruder = Visitor.None;
        WolfStunned = false;
        ElephantChannel = -1;
        hiddenSince = -1;
        nextVisit = time + Settings.visitInterval;
        nextTerry = Math.Max(nextTerry, time + 5);
    }

    private void StartApproach(Visitor kind, int target, double time)
    {
        Approaching = kind;
        ApproachRoom = kind == Visitor.Wolf ? pirateShip : kind == Visitor.Elephant ? station : wheel;
        approachTarget = target;
        nextApproachStep = time + Settings.approachStep;
    }

    private void AdvanceApproach(double time, int room, bool running)
    {
        if (!PassesMovementRoll(VisitorKind(Approaching), time, ref nextApproachStep)) return;
        int previous = ApproachRoom;
        if (previous != approachTarget) ApproachRoom = NextToward(previous, approachTarget);
        nextApproachStep = time + Settings.approachStep;
        if (!running && room == ApproachRoom)
        {
            Intruder = Approaching;
            if (Intruder == Visitor.Elephant)
            {
                Response = (ElephantResponse)random.Next(3);
                if (Response != ElephantResponse.Flash)
                {
                    var working = exits[room].FindAll(i => !IsBroken(i));
                    if (!IsBroken(room)) ElephantChannel = room;
                    else if (working.Count > 0) ElephantChannel = working[random.Next(working.Count)];
                    else Response = ElephantResponse.Flash;
                }
            }
            IntruderRoom = room;
            IntruderDeadline = time + (Intruder == Visitor.Elephant ? Settings.elephantReaction : Intruder == Visitor.Wolf ? Settings.wolfReaction : Settings.falconReaction);
        }
        else if (ApproachRoom != approachTarget || previous != approachTarget) return; // Briefly search the empty target.
        Approaching = Visitor.None;
        ApproachRoom = -1;
        if (Intruder == Visitor.None) EndVisit(time);
    }

    private void TickVisit(double time, int room, bool running, bool hidden)
    {
        if (Approaching != Visitor.None)
        {
            AdvanceApproach(time, room, running);
            return;
        }
        if (Intruder == Visitor.None)
        {
            if (time < nextVisit || running || Terry == room || AttackAt >= 0 || Kesha >= 0 || Umi >= 0) return;
            Visitor next = visitors[visits % visitors.Count];
            visits++;
            if (!PassesMovementRoll(VisitorKind(next), time, ref nextVisit)) return;
            StartApproach(next, room, time);
            return;
        }
        if (Intruder == Visitor.Elephant && Response == ElephantResponse.Hide)
        {
            if (!hidden) hiddenSince = -1;
            else if (hiddenSince < 0) hiddenSince = time;
            if (time >= IntruderDeadline && hiddenSince >= 0 && hiddenSince + Settings.elephantHide <= IntruderDeadline)
            {
                EndVisit(time);
                return;
            }
        }
        if (time >= IntruderDeadline) Caught = true;
        else if (Intruder == Visitor.Elephant && Response == ElephantResponse.Run && !running && room != IntruderRoom)
        {
            // God follows the first escape and searches the arrival post.
            IntruderRoom = room;
            bool searchesCover = !IsBroken(room) && random.Next(2) == 0;
            Response = searchesCover ? ElephantResponse.Hide : ElephantResponse.Flash;
            ElephantChannel = searchesCover ? room : -1;
            IntruderDeadline = time + Settings.elephantFollowup;
        }
        else if (WolfStunned && !running && room != IntruderRoom && !exits[IntruderRoom].Contains(room))
            EndVisit(time);
    }

    public void Tick(double time, int room, bool running, bool canRepair, bool hidden = false, int feed = -1, bool peekingFromCover = false)
    {
        if (Caught) return;

        if (!running && AttackAt >= 0 && time >= AttackAt) { Caught = true; return; }
        if (running) Depart();
        if (visitors.Count > 0) TickVisit(time, room, running, hidden);
        if (Caught) return;
        if (Approaching == Visitor.None && Intruder == Visitor.None && Settings.kesha) TickKesha(time, room, running, hidden, feed);
        if (Caught) return;
        if (Approaching == Visitor.None && Intruder == Visitor.None && Settings.umi && Kesha < 0) TickUmi(time, room, running, hidden || peekingFromCover);
        if (Caught) return;
        if (Approaching == Visitor.None && Intruder == Visitor.None && !running && Kesha < 0 && Umi < 0 && Settings.terry && (!terryAwake || Terry != room) && PassesMovementRoll(ParkMascot.Terry, time, ref nextTerry))
        {
            terryAwake = true;
            if (Terry != room) Terry = NextToward(Terry, room);
            nextTerry = time + random.Next(Settings.terryStepMin, Math.Max(Settings.terryStepMin, Settings.terryStepMax) + 1);
        }
        if (Approaching == Visitor.None && Intruder == Visitor.None && !running && terryAwake && Terry == room && AttackAt < 0) AttackAt = time + Settings.terryReaction;

        if (guarded >= 0 && time >= leaveAt)
        {
            guarded = -1;
            var neighbours = exits[Larry];
            Larry = neighbours[random.Next(neighbours.Count)];
        }
        if (!canRepair || room != repairRoom || !CanRepair(room)) repairAt = -1;
        if (Repairing && time >= repairAt) { damaged.Remove(room); repairAt = -1; }
        if (ElephantChannel >= 0 || Kesha >= 0 || !Settings.larry || Failures >= Settings.sabotageLimit || !PassesMovementRoll(ParkMascot.Larry, time, ref nextLarry)) return;
        var choices = exits[Larry].FindAll(n => !damaged.Contains(n));
        if (Settings.targetViewedCamera && choices.Contains(feed)) Larry = feed;
        else if (choices.Count > 0) Larry = choices[random.Next(choices.Count)];
        else if (damaged.Contains(Larry))
        {
            // Walk through previously visited rooms to reach a fresh camera.
            Larry = exits[Larry][random.Next(exits[Larry].Count)];
            nextLarry = time + Settings.retrySeconds;
            return;
        }
        // An unpaired camera has no live signal for Larry to disrupt.
        if (Larry == inactiveCamera || available?.Invoke(Larry) == false) { nextLarry = time + Settings.retrySeconds; return; }
        guarded = Larry;
        damaged.Add(Larry);
        Failures++;
        leaveAt = time + Settings.guardSeconds;
        nextLarry = time + Settings.sabotageInterval;
    }
}
