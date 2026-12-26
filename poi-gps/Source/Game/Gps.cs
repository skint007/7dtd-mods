using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using InControl;
using UnityEngine;

namespace PoiGps
{
    /// <summary>
    /// What happens on a press of the key: copy the blocks around the player (a little each frame), work out
    /// the way on another thread, then show it and keep up with the player until it fades.
    /// </summary>
    internal static class Gps
    {
        // How much of a maker's route to walk out in one go, in what it costs to walk.
        private const float RouteAhead = 170f;
        private const float ProgressSeconds = 0.5f;

        private sealed class Job
        {
            internal PrefabInstance Poi;
            internal string Name;
            internal PoiFrame Frame;
            internal WorldReader Reader;
            internal Vector3i Feet;
            internal int Furthest;
            internal bool Pressed;
            internal Task<Answer> Work;
            internal float Started;
        }

        /// <summary>The way in world blocks, ready to draw.</summary>
        private sealed class Answer
        {
            internal GuideResult Result;
            internal readonly List<WayView.Corner> Line = new List<WayView.Corner>();
            internal bool Whole;
            internal bool ThroughLock;
            internal int JoinedAt = -1;
            internal double Milliseconds;
        }

        private static readonly Dictionary<int, RouteProgress> Progress = new Dictionary<int, RouteProgress>();

        private static Job job;
        private static WayView view;
        private static PrefabInstance shownPoi;
        private static readonly Follower Follow = new Follower();
        private static readonly ProgressWatch Watch = new ProgressWatch();

        private static PrefabInstance watched;
        private static float hideAt, nextProgress;
        private static bool asked;

        /// <summary>The same as pressing the key, for anything that can't press one.</summary>
        internal static void Press() => asked = true;

        internal static void Update()
        {
            PlayerAction show = PoiGpsMod.Actions?.Show;
            bool pressed = asked || (show != null && show.WasPressed);
            asked = false;
            if (!pressed && job == null && view == null && !(Watch.On && Time.time >= nextProgress))
            {
                return;
            }

            World world = GameManager.Instance.World;
            EntityPlayerLocal player = world?.GetPrimaryPlayer();
            if (player == null || player.IsDead())
            {
                Hide();
                return;
            }

            if (Watch.On && Time.time >= nextProgress)
            {
                nextProgress = Time.time + ProgressSeconds;
                NoteProgress(player);
            }

            if (pressed && !IsUiBlocking(player))
            {
                Ask(world, player, true);
            }

            if (job != null)
            {
                WorkOn(player);
            }

            if (view != null)
            {
                KeepUp(world, player);
            }
        }

        internal static void Clear()
        {
            Hide();
            Watch.Stop();
            watched = null;
            shownPoi = null;
            asked = false;
            nextProgress = 0f;
            Progress.Clear();
            Places.Clear();
            BlockReader.Clear();
            Planner.Memory.Clear();
            PoiGrid.Forget();
        }

        // A job whose blocks are still being read owns its grid. Later on the other thread hands it back.
        private static void Drop()
        {
            if (job != null && job.Work == null)
            {
                job.Reader.Grid.Release();
            }

            job = null;
        }

        private static void Hide()
        {
            Drop();
            view?.Destroy();
            view = null;
        }

        // Chat, console, inventory, map, and menus all own the keyboard while they are open.
        private static bool IsUiBlocking(EntityPlayerLocal player)
        {
            GUIWindowManager windows = LocalPlayerUI.GetUIForPlayer(player)?.windowManager;
            return windows == null || windows.IsInputActive() || windows.IsCursorWindowOpen() || windows.IsModalWindowOpen();
        }

        private static RouteProgress ProgressAt(PrefabInstance poi)
        {
            if (!Progress.TryGetValue(poi.id, out RouteProgress progress))
            {
                Progress[poi.id] = progress = new RouteProgress();
            }

            return progress;
        }

        // In a POI with a maker's route, remember how far along it the player has been, so the way picks up ahead of that.
        private static void NoteProgress(EntityPlayerLocal player)
        {
            if (Watch.StillOn(Time.time, Places.Outside(watched, player.position)) && Places.Known[Places.NameOf(watched)]?.Route is List<int[]> route)
            {
                Vector3i feet = World.worldToBlockPos(player.position + new Vector3(0f, 0.1f, 0f));
                Places.FrameOf(watched).ToLocal(feet.x, feet.y, feet.z, out int x, out int y, out int z);
                ProgressAt(watched).Pass(route, x, y, z);
            }
        }

        private static void Ask(World world, EntityPlayerLocal player, bool pressed)
        {
            PrefabInstance poi = Places.At(world, player.position);
            if (poi == null)
            {
                if (pressed)
                {
                    Say(player, "poiGpsNoPoi");
                }

                return;
            }

            Vector3i feet = World.worldToBlockPos(player.position + new Vector3(0f, 0.1f, 0f));
            string name = Places.NameOf(poi);
            if (pressed && Places.HasRoute(name))
            {
                watched = poi;
                Watch.Pressed(Time.time);
            }

            Follow.Asked(player.position.x, player.position.y, player.position.z);
            Drop();
            job = new Job
            {
                Poi = poi,
                Name = name,
                Frame = Places.FrameOf(poi),
                Feet = feet,
                Furthest = Places.HasRoute(name) ? ProgressAt(poi).Furthest : -1,
                Reader = new WorldReader(world, poi.boundingBoxPosition, poi.boundingBoxSize, feet),
                Pressed = pressed,
                Started = Time.realtimeSinceStartup,
            };
        }

        private static void WorkOn(EntityPlayerLocal player)
        {
            Job now = job;
            if (now.Work == null)
            {
                if (now.Reader.Read())
                {
                    string path = Places.FileOf(now.Poi);
                    Places.Cache known = Places.Known;
                    now.Work = Task.Run(() => WorkOut(now, path, known));
                }

                return;
            }

            if (!now.Work.IsCompleted)
            {
                return;
            }

            job = null;
            if (now.Work.IsFaulted)
            {
                Log.Warning($"[POI GPS] {now.Name}: {now.Work.Exception?.GetBaseException()}");
                Say(player, "poiGpsNoWay");
                return;
            }

            Answer answer = now.Work.Result;
            Log.Out($"[POI GPS] {now.Name}: {answer.Result}, {answer.Milliseconds:0} ms to plan, {now.Reader.Spent:0.0} ms to read (at most {now.Reader.Worst:0.0} in a frame), {Time.realtimeSinceStartup - now.Started:0.00} s in all");
            if (answer.Result != GuideResult.Found)
            {
                if (now.Pressed || answer.Result == GuideResult.Arrived)
                {
                    Say(player, answer.Result == GuideResult.Arrived ? "poiGpsArrived" : answer.Result == GuideResult.NoGoal ? "poiGpsNoGoal" : "poiGpsNoWay");
                }

                // The line on show no longer leads anywhere the player can go.
                if (view != null)
                {
                    hideAt = Mathf.Min(hideAt, Time.time);
                }

                return;
            }

            if (answer.JoinedAt >= 0)
            {
                ProgressAt(now.Poi).Joined(answer.JoinedAt);
            }

            view ??= new WayView();
            view.Show(answer.Line, player.position);
            Follow.Shown(answer.Whole);
            shownPoi = now.Poi;
            if (now.Pressed)
            {
                hideAt = Time.time + GpsSettings.Seconds;
                if (answer.ThroughLock)
                {
                    Say(player, "poiGpsLocked");
                }
            }
        }

        private static void KeepUp(World world, EntityPlayerLocal player)
        {
            float left = hideAt - Time.time;
            if (!view.Draw(player.position, left))
            {
                view.Destroy();
                view = null;
                return;
            }

            if (job != null || left <= 0f)
            {
                return;
            }

            Vector3 at = player.position;
            switch (Follow.Step(Time.time, at.x, at.y, at.z, view.Left, view.Apart, GpsSettings.Distance + 8f, view.Blocked))
            {
                case Follower.Next.Arrived:
                    Say(player, "poiGpsArrived");
                    hideAt = Time.time;
                    break;
                case Follower.Next.Replan when left > 1f && Places.At(world, at) == shownPoi:
                    Ask(world, player, false);
                    break;
            }
        }

        private static void Say(EntityPlayerLocal player, string key) => GameManager.ShowTooltip(player, Localization.Get(key), _showImmediately: true);

        // Not on the main thread: only the grid, the files and plain numbers from here on.
        private static Answer WorkOut(Job job, string prefabPath, Places.Cache known)
        {
            Stopwatch clock = Stopwatch.StartNew();
            PoiGrid grid = job.Reader.Grid;
            Vector3i corner = job.Reader.Corner;
            var answer = new Answer();
            try
            {
                Place place = Places.Get(known, job.Name, prefabPath, job.Frame);
                var guide = new Guide(grid);
                int start = job.Reader.CellAt(job.Feet);
                int Cell(int[] local)
                {
                    job.Frame.ToWorld(local[0], local[1], local[2], out int x, out int y, out int z);
                    return job.Reader.CellAt(new Vector3i(x, y, z));
                }

                Wiring.Connect(grid, place.Triggers, job.Reader.Controls, Cell);
                if (place.Route != null)
                {
                    answer.Result = guide.AlongRoute(start, place.Route.ConvertAll(Cell), job.Furthest, RouteAhead);
                    answer.JoinedAt = guide.JoinedAt;
                }
                else
                {
                    answer.Result = guide.ToStash(start, place.Stash.ConvertAll(Cell).FindAll(c => c >= 0));
                }

                answer.Whole = guide.Complete;
                answer.ThroughLock = guide.ThroughLock;
                if (answer.Result == GuideResult.Found)
                {
                    foreach (WayPoint point in WayLine.Draw(guide.Planner, guide.Way))
                    {
                        answer.Line.Add(new WayView.Corner
                        {
                            At = new Vector3(corner.x + point.X, corner.y + point.Y, corner.z + point.Z),
                            OffFloor = point.OffFloor,
                            Use = point.Use == null ? null : Array.ConvertAll(point.Use, block => BoxOf(grid, corner, block)),
                            Smash = point.Smash == null ? null : Array.ConvertAll(point.Smash, block => BoxOf(grid, corner, block)),
                        });
                    }
                }
            }
            finally
            {
                grid.Release();
            }

            answer.Milliseconds = clock.Elapsed.TotalMilliseconds;
            return answer;
        }

        private static Bounds BoxOf(PoiGrid grid, Vector3i corner, int block)
        {
            var at = new Vector3(corner.x + grid.X(block), corner.y + grid.Y(block), corner.z + grid.Z(block));
            var box = new Bounds(at + new Vector3(0.5f, 0.5f, 0.5f), Vector3.one);
            foreach (CellShape cell in grid.Info(block).Cells)
            {
                box.Encapsulate(new Bounds(at + new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f), Vector3.one));
            }

            return box;
        }
    }
}
