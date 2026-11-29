using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Warband
{
    /// <summary>
    /// What turns a player-built hall into a Warband Hall. Checked around the Warband Table.
    /// </summary>
    internal static class WarbandHallRules
    {
        public const float Radius = 15f;
        public const int MinSeats = 4;

        internal struct Result
        {
            public bool UnderRoof;
            public bool FireBurning;
            public bool HasArms;   // weapon rack (item stand) or armor stand
            public int Seats;

            public bool IsOpen => UnderRoof && FireBurning && HasArms && Seats >= MinSeats;

            public string Checklist()
            {
                var sb = new StringBuilder();
                Line(sb, UnderRoof, "Under a roof");
                Line(sb, FireBurning, "A burning fire nearby");
                Line(sb, HasArms, "A weapon rack or armor stand");
                Line(sb, Seats >= MinSeats, $"Seats for warriors: {Mathf.Min(Seats, MinSeats)}/{MinSeats}");
                return sb.ToString().TrimEnd('\n');
            }

            private static void Line(StringBuilder sb, bool ok, string text) =>
                sb.Append(ok ? "<color=#7CFC7C>[x]</color> " : "<color=#FF7A6A>[ ]</color> ").Append(text).Append('\n');
        }

        private static readonly List<Piece> Pieces = new List<Piece>();

        public static Result Check(Vector3 tablePos)
        {
            var r = new Result();

            try
            {
                Cover.GetCoverForPoint(tablePos + Vector3.up * 1f, out float _, out bool underRoof);
                r.UnderRoof = underRoof;
            }
            catch (System.Exception e) { LogOnce("roof check", e); }

            Pieces.Clear();
            try { Piece.GetAllPiecesInRadius(tablePos, Radius, Pieces); }
            catch (System.Exception e) { LogOnce("piece search", e); return r; }

            foreach (Piece p in Pieces)
            {
                if (p == null) continue;
                try
                {
                    if (!r.FireBurning)
                    {
                        Fireplace fire = p.GetComponent<Fireplace>();
                        ZNetView nv = fire != null ? fire.GetComponent<ZNetView>() : null;
                        if (fire != null && nv != null && nv.IsValid() && fire.IsBurning()) r.FireBurning = true;
                    }

                    if (!r.HasArms &&
                        (p.GetComponentInChildren<ItemStand>() != null || p.GetComponentInChildren<ArmorStand>() != null))
                        r.HasArms = true;

                    if (p.GetComponentInChildren<Chair>() != null) r.Seats++;
                }
                catch (System.Exception e) { LogOnce("checking " + p.name, e); }
            }
            return r;
        }

        private static readonly HashSet<string> Logged = new HashSet<string>();

        /// <summary>Logs each kind of failure once, so the log shows the cause without spamming.</summary>
        public static void LogOnce(string what, System.Exception e)
        {
            if (Logged.Add(what)) Jotunn.Logger.LogError($"Warband Hall: {what} failed: {e}");
        }
    }
}
