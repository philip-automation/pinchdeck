using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Linq;

namespace Pinchdeck
{
    struct Contact
    {
        public int Id; public double X, Y; // millimetres
        public Contact(int id, double x, double y) { Id = id; X = x; Y = y; }
    }

    enum Gesture { None = 0, Pinch = 1, Spread = 2, Left = 3, Right = 4, Up = 5, Down = 6 }

    /// <summary>
    /// The one place that decides what four or five fingers are doing. A touch (from the first finger down to the last
    /// one up) gets one verdict at most. Positions are compared finger by finger, so a finger that leaves the pad never
    /// looks like a movement. Three fingers belong to Mission Control; here they are only watched, to tell it when they
    /// are closing in on each other: that is a pinch whose last finger has not landed yet, not a swipe.
    /// </summary>
    sealed class GestureJudge
    {
        const int Needed = 4, Enough = 3;
        const double CloseRatio = 0.86, OpenRatio = 1.16, PinchTravel = 3.5, PinchShare = 0.5; // share of the hand's own movement
        const double SwipeTravel = 12, SwipeShare = 0.3;
        const double HoldTravel = 1.0, HoldShare = 0.5;
        const double ForeignTravel = 8;

        struct Change { public int N; public double From, To, Dx, Dy; public double Shift { get { return Math.Sqrt(Dx * Dx + Dy * Dy); } } }

        Dictionary<int, Contact> land, wide, tight; // the fingers as they landed / furthest apart / closest together
        bool foreign;                               // a three-finger swipe was well under way when the fourth finger touched
        long last = -100000, began;
        double closest, widest, farthest;

        public int Fingers { get; private set; }
        public int Most { get; private set; }
        public int Sequence { get; private set; }
        public Gesture Verdict { get; private set; }
        public bool Converging { get; private set; }
        /// <summary>Four fingers have been down, and nothing else may use this touch until the hand is off the pad.</summary>
        public bool Ours { get { return Most >= Needed && !foreign; } }

        public string Summary
        {
            get
            {
                return string.Format(CultureInfo.InvariantCulture, "{0} fingers, {1} ms, closed by {2:0.0} mm, opened by {3:0.0} mm, moved {4:0.0} mm",
                    Most, last - began, closest, widest, farthest);
            }
        }

        /// <returns>The verdict, once, in the frame in which it is reached.</returns>
        public Gesture Feed(IList<Contact> now, long ms)
        {
            if (now.Count == 0 || ms - last > 400) Reset(ms);
            last = ms;
            Fingers = now.Count;
            if (now.Count == 0) return Gesture.None;

            if (now.Count > Most)
            {
                if (Most == Needed - 1 && now.Count >= Needed)
                {
                    var before = Measure(land, now);
                    foreign = before.N >= Enough && before.Shift >= ForeignTravel && !Converging;
                }
                Most = now.Count;
                if (Verdict == Gesture.None) Restart(now); // a finger more has landed: measure from here
                Converging = false;
                return Gesture.None;
            }
            if (Verdict != Gesture.None || foreign || now.Count < Enough) return Gesture.None;

            if (Most < Needed)
            {
                var t = Measure(land, now);
                double d = Math.Abs(t.From - t.To);
                Converging = t.N >= Enough && d > HoldTravel && d > t.Shift * HoldShare;
                return Gesture.None;
            }

            if (now.Count >= Needed && now.Count(c => land.ContainsKey(c.Id)) < Enough) Restart(now); // the pad has renumbered the fingers

            Change close = Measure(wide, now), open = Measure(tight, now), move = Measure(land, now);
            if (move.N < Enough) return Gesture.None;
            closest = Math.Max(closest, close.From - close.To);
            widest = Math.Max(widest, open.To - open.From);
            farthest = Math.Max(farthest, move.Shift);

            if (close.N >= Enough && IsPinch(close.From - close.To, close) && close.To <= close.From * CloseRatio) Verdict = Gesture.Pinch;
            else if (open.N >= Enough && IsPinch(open.To - open.From, open) && open.To >= open.From * OpenRatio) Verdict = Gesture.Spread;
            else if (move.Shift >= SwipeTravel && Math.Abs(move.To - move.From) <= move.Shift * SwipeShare)
                Verdict = Math.Abs(move.Dx) > Math.Abs(move.Dy) ? (move.Dx < 0 ? Gesture.Left : Gesture.Right) : (move.Dy < 0 ? Gesture.Up : Gesture.Down);
            if (Verdict != Gesture.None) return Verdict;

            if (now.Count >= Needed)
            {
                if (now.All(c => wide.ContainsKey(c.Id)) && close.To > close.From) wide = Snapshot(now);
                if (now.All(c => tight.ContainsKey(c.Id)) && open.To < open.From) tight = Snapshot(now);
            }
            return Gesture.None;
        }

        static bool IsPinch(double travel, Change c) { return travel >= PinchTravel && travel >= c.Shift * PinchShare; }

        void Restart(IList<Contact> now) { land = wide = tight = Snapshot(now); }

        void Reset(long ms)
        {
            if (Most > 0) Sequence++;
            land = wide = tight = null;
            Most = Fingers = 0; Verdict = Gesture.None; Converging = foreign = false;
            began = ms; closest = widest = farthest = 0;
        }

        static Change Measure(Dictionary<int, Contact> start, IList<Contact> now)
        {
            var r = new Change();
            if (start == null) return r;
            var cur = now.Where(c => start.ContainsKey(c.Id)).ToList();
            r.N = cur.Count;
            if (cur.Count == 0) return r;
            var was = cur.Select(c => start[c.Id]).ToList();
            r.From = Spread(was); r.To = Spread(cur);
            r.Dx = cur.Average(c => c.X) - was.Average(c => c.X);
            r.Dy = cur.Average(c => c.Y) - was.Average(c => c.Y);
            return r;
        }

        static Dictionary<int, Contact> Snapshot(IEnumerable<Contact> now)
        {
            var d = new Dictionary<int, Contact>();
            foreach (var c in now) d[c.Id] = c;
            return d;
        }

        /// <summary>Root mean square distance of the fingers from their common centre.</summary>
        static double Spread(IList<Contact> p)
        {
            double cx = p.Average(c => c.X), cy = p.Average(c => c.Y);
            return Math.Sqrt(p.Average(c => (c.X - cx) * (c.X - cx) + (c.Y - cy) * (c.Y - cy)));
        }
    }

    /// <summary>
    /// Optional: the Windhawk mod "macOS Gestures - Mission Control" also wants the fingers. Our build of it
    /// (extras/mission-control) reads a few numbers from shared memory and gets a message when something has been decided.
    /// </summary>
    sealed class TouchLink
    {
        const int Magic = 0x47505041, Message = Native.WM_APP + 20;
        const string OverlayClass = "MacGesturesMissionControlOverlay";
        readonly MemoryMappedFile map;
        readonly MemoryMappedViewAccessor v;

        public TouchLink(string name = @"Local\Pinchdeck.Touch.5E1C7A2B")
        {
            map = MemoryMappedFile.CreateOrOpen(name, 64);
            v = map.CreateViewAccessor(0, 64);
            On = false;
        }

        /// <summary>Off: the mod behaves as if Pinchdeck were not there.</summary>
        public bool On
        {
            set
            {
                v.Write(8, 0); v.Write(12, 0); v.Write(16, 0); v.Write(24, 0);
                v.Write(0, value ? Magic : 0);
            }
        }

        /// <summary>The mod is there and has taken the gestures over from Windows.</summary>
        public bool Linked
        {
            get { int beat = v.ReadInt32(44); return beat != 0 && unchecked(Environment.TickCount - beat) < 10000; }
        }

        public void Publish(GestureJudge j)
        {
            v.Write(8, j.Fingers);
            v.Write(12, j.Ours ? j.Most : Math.Min(j.Most, 3));
            v.Write(16, (int)j.Verdict);
            v.Write(20, j.Sequence);
            v.Write(24, j.Converging ? 1 : 0);
            v.Write(4, Environment.TickCount);
        }

        /// <summary>0 = four fingers are down, otherwise the gesture.</summary>
        public void Post(int code)
        {
            IntPtr h = Native.FindWindowW(OverlayClass, null);
            if (h != IntPtr.Zero) Native.PostMessageW(h, Message, new IntPtr(code), IntPtr.Zero);
        }

        public static bool MissionControlVisible()
        {
            IntPtr h = Native.FindWindowW(OverlayClass, null);
            return h != IntPtr.Zero && Native.IsWindowVisible(h);
        }

        /// <summary>What the mod has written back, for the log.</summary>
        public string Report()
        {
            return string.Format("mission control: gestures {0}, events {1}, cancelled {2}, last action {3}", v.ReadInt32(32), v.ReadInt32(36), v.ReadInt32(48), v.ReadInt32(40));
        }
    }
}
