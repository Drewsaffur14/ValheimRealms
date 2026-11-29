using System.Collections.Generic;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>
    /// Lets squad members ride boats. NPC pathfinding can't board a ship reliably, so when the
    /// owner is aboard, any following squad member within range "boards": it takes a free seat
    /// (Chair on the ship) or a deck spot, is pinned there while the ship moves, and gets off
    /// next to the owner when the owner leaves the ship.
    ///
    /// Runs only on the client that owns the NPC; position and sit animation sync to everyone
    /// through ZSyncTransform / ZSyncAnimation.
    /// </summary>
    internal class SquadBoarding : MonoBehaviour
    {
        private const float BoardRange = 30f;        // how close to the ship a follower must be
        private const float LeaveDelay = 1.5f;       // owner must be off the ship this long
        private const float ScanInterval = 0.5f;

        // Seats/deck spots taken by squad members on this client: ship -> occupied seat keys
        private static readonly Dictionary<Ship, HashSet<string>> Occupied = new Dictionary<Ship, HashSet<string>>();

        private ZNetView _nview;
        private SquadMember _member;
        private MonsterAI _ai;
        private Rigidbody _body;
        private Collider[] _colliders;
        private ZSyncAnimation _zanim;

        private Ship _ship;
        private Transform _seat;          // chair attach point, or null for a deck spot
        private Vector3 _deckLocalPos;    // deck spot in ship-local space
        private string _seatKey;
        private string _sitAnim;
        private float _ownerOffShipSince = -1f;
        private float _nextScan;

        public bool IsAboard => _ship != null;

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _member = GetComponent<SquadMember>();
            _ai = GetComponent<MonsterAI>();
            _body = GetComponent<Rigidbody>();
            _colliders = GetComponentsInChildren<Collider>();
            _zanim = GetComponent<ZSyncAnimation>();
        }

        private void OnDestroy() => ReleaseSeat();

        private void Update()
        {
            if (_nview == null || !_nview.IsValid() || !_nview.IsOwner()) return;
            if (Time.time < _nextScan) return;
            _nextScan = Time.time + ScanInterval;

            Player owner = FindOwner();

            if (IsAboard)
            {
                bool shouldLeave = _ship == null || owner == null || !_member.IsFollowing ||
                                   !IsOnShip(owner, _ship);
                if (shouldLeave)
                {
                    if (_ownerOffShipSince < 0f) _ownerOffShipSince = Time.time;
                    if (_ship == null || !_member.IsFollowing || Time.time - _ownerOffShipSince >= LeaveDelay)
                        Disembark(owner);
                }
                else _ownerOffShipSince = -1f;
                return;
            }

            if (owner == null || !_member.IsFollowing) return;
            Ship ship = FindShipOf(owner);
            if (ship == null) return;
            if (Vector3.Distance(transform.position, ship.transform.position) > BoardRange) return;
            Board(ship);
        }

        private void LateUpdate()
        {
            if (!IsAboard || _nview == null || !_nview.IsValid() || !_nview.IsOwner()) return;
            if (_ship == null) { Disembark(FindOwner()); return; }

            Vector3 pos;
            Quaternion rot;
            if (_seat != null)
            {
                pos = _seat.position;
                rot = _seat.rotation;
            }
            else
            {
                pos = _ship.transform.TransformPoint(_deckLocalPos);
                rot = Quaternion.LookRotation(_ship.transform.forward, Vector3.up);
            }
            transform.SetPositionAndRotation(pos, rot);
            if (_body != null)
            {
                _body.position = pos;
                _body.rotation = rot;
            }
        }

        // ------------------------------------------------------------ board / leave

        private void Board(Ship ship)
        {
            if (!PickSeat(ship)) return;

            _ship = ship;
            _ownerOffShipSince = -1f;

            _ai.SetFollowTarget(null);
            if (_body != null) { _body.velocity = Vector3.zero; _body.isKinematic = true; }
            foreach (Collider c in _colliders) if (c != null) c.enabled = false; // don't shove the ship

            if (_seat != null && _zanim != null && !string.IsNullOrEmpty(_sitAnim))
                _zanim.SetBool(_sitAnim, true);
        }

        private void Disembark(Player owner)
        {
            if (_zanim != null && !string.IsNullOrEmpty(_sitAnim)) _zanim.SetBool(_sitAnim, false);

            foreach (Collider c in _colliders) if (c != null) c.enabled = true;
            if (_body != null) { _body.isKinematic = false; _body.velocity = Vector3.zero; }

            // Step off next to the owner (they're the one who just reached land).
            if (owner != null)
            {
                Vector3 spot = owner.transform.position - owner.transform.forward * 1.5f +
                               owner.transform.right * Random.Range(-1.5f, 1.5f) + Vector3.up * 0.3f;
                transform.position = spot;
                if (_body != null) _body.position = spot;
            }

            ReleaseSeat();
            _ship = null;
            _seat = null;
            _sitAnim = null;
            _ownerOffShipSince = -1f;

            if (_member.IsFollowing && owner != null) _ai.SetFollowTarget(owner.gameObject);
        }

        // ------------------------------------------------------------ seats

        private bool PickSeat(Ship ship)
        {
            if (!Occupied.TryGetValue(ship, out HashSet<string> taken))
                Occupied[ship] = taken = new HashSet<string>();

            // 1) Benches / chairs on the ship
            Chair[] chairs = ship.GetComponentsInChildren<Chair>();
            for (int i = 0; i < chairs.Length; i++)
            {
                string key = "chair" + i;
                if (taken.Contains(key) || chairs[i].m_attachPoint == null) continue;
                if (PlayerNear(chairs[i].m_attachPoint.position, 0.8f)) continue; // a player is sitting there
                taken.Add(key);
                _seatKey = key;
                _seat = chairs[i].m_attachPoint;
                _sitAnim = string.IsNullOrEmpty(chairs[i].m_attachAnimation) ? "attach_chair" : chairs[i].m_attachAnimation;
                return true;
            }

            // 2) Deck spots along the middle of the ship
            for (int i = 0; i < 12; i++)
            {
                string key = "deck" + i;
                if (taken.Contains(key)) continue;
                float z = ((i / 2) - 2.5f) * 1.4f;          // spread fore/aft
                float x = (i % 2 == 0) ? -0.6f : 0.6f;      // two columns
                if (!TryFindDeck(ship, new Vector3(x, 0f, z), out Vector3 local)) continue;
                taken.Add(key);
                _seatKey = key;
                _seat = null;
                _deckLocalPos = local;
                return true;
            }
            return false; // boat is full
        }

        private static bool TryFindDeck(Ship ship, Vector3 localXZ, out Vector3 localPos)
        {
            Vector3 top = ship.transform.TransformPoint(new Vector3(localXZ.x, 6f, localXZ.z));
            foreach (RaycastHit hit in Physics.RaycastAll(top, Vector3.down, 10f))
            {
                if (hit.collider.GetComponentInParent<Ship>() != ship) continue;
                localPos = ship.transform.InverseTransformPoint(hit.point + Vector3.up * 0.05f);
                return true;
            }
            localPos = Vector3.zero;
            return false;
        }

        private void ReleaseSeat()
        {
            if (_ship != null && _seatKey != null && Occupied.TryGetValue(_ship, out HashSet<string> taken))
            {
                taken.Remove(_seatKey);
                if (taken.Count == 0) Occupied.Remove(_ship);
            }
            _seatKey = null;
        }

        // ------------------------------------------------------------ helpers

        private Player FindOwner()
        {
            long id = _member.OwnerId;
            foreach (Player p in Player.GetAllPlayers())
                if (p != null && p.GetPlayerID() == id) return p;
            return null;
        }

        private static Ship FindShipOf(Player player)
        {
            foreach (Ship ship in FindObjectsOfType<Ship>())
                if (IsOnShip(player, ship)) return ship;
            return null;
        }

        /// <summary>True if the player is standing, sitting or steering inside the ship's hull area.</summary>
        private static bool IsOnShip(Player player, Ship ship)
        {
            if (player == null || ship == null) return false;
            Collider hull = ship.m_floatCollider;
            Vector3 p = player.transform.position;
            if (hull == null) return Vector3.Distance(p, ship.transform.position) < 5f;

            Bounds b = hull.bounds;
            b.Expand(new Vector3(1f, 0f, 1f));
            b.max += Vector3.up * 4f;   // the deck sits above the float collider
            return b.Contains(p);
        }

        private static bool PlayerNear(Vector3 pos, float radius)
        {
            foreach (Player p in Player.GetAllPlayers())
                if (p != null && Vector3.Distance(p.transform.position, pos) < radius) return true;
            return false;
        }
    }
}
