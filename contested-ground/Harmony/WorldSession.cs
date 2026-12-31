using System;
using System.Collections.Generic;
using System.Xml;

namespace ContestedGround
{
    /// <summary>
    /// What one system does as a world comes and goes, all optional. See <see cref="WorldParts"/>
    /// for the list, and <see cref="WorldSession"/> for when each is called.
    /// </summary>
    internal sealed class WorldPart
    {
        internal readonly string Name;

        // The server's (or host's) world, from its start to its end.

        /// <summary>A world is starting, before its save is read.</summary>
        internal Action Starting;

        /// <summary>From and to the root of the save. One that throws makes the whole save unreadable, or fails it.</summary>
        internal Action<XmlElement> Read;
        internal Action<XmlElement> Write;

        /// <summary>Its save is read, if it has one.</summary>
        internal Action Started;

        /// <summary>Every update of the server. Each part throttles itself.</summary>
        internal Action Update;

        /// <summary>The world is about to close: the last save comes next.</summary>
        internal Action Closing;

        /// <summary>A client's game connected, and again as its player is added: for what it needs before any entity.</summary>
        internal Action<ClientInfo> Loading;

        /// <summary>A client's player is in the world, before <see cref="Spawned"/>.</summary>
        internal Action<ClientInfo> Joined;

        /// <summary>Someone's player spawned, the host's own too.</summary>
        internal Action<EntityPlayer, RespawnType> Spawned;

        /// <summary>Something died: who, and who killed it (null for nobody).</summary>
        internal Action<EntityAlive, EntityAlive> Killed;

        // Everywhere.

        /// <summary>Every update of a game with a player at it.</summary>
        internal Action ClientUpdate;

        /// <summary>
        /// The world is gone, on servers and clients alike: forgets everything about it. What
        /// isn't cleared here is still there in the next world.
        /// </summary>
        internal Action Stop;

        internal WorldPart(string name)
        {
            Name = name;
        }
    }

    /// <summary>
    /// Takes the mod's systems through a world's life, in the order they're listed. One that throws
    /// is reported and doesn't keep the others from their turn, except while reading or writing
    /// the save, where half a save is worse than none.
    /// </summary>
    internal sealed class WorldSession
    {
        private readonly IReadOnlyList<WorldPart> parts;
        private readonly Action<WorldPart, Exception> failed;

        internal WorldSession(IReadOnlyList<WorldPart> parts, Action<WorldPart, Exception> failed)
        {
            this.parts = parts;
            this.failed = failed;
        }

        /// <summary>Whether a server's world is up: from <see cref="Start"/> to <see cref="Stop"/>.</summary>
        internal bool Running { get; private set; }

        /// <summary>Starts a server's world. <paramref name="load"/> reads the save, through <see cref="Read"/>.</summary>
        internal void Start(Action load)
        {
            Each(p => p.Starting, start => start());
            load();
            Running = true;
            Each(p => p.Started, started => started());
        }

        internal void Read(XmlElement root)
        {
            foreach (WorldPart part in parts)
            {
                part.Read?.Invoke(root);
            }
        }

        internal void Write(XmlElement root)
        {
            foreach (WorldPart part in parts)
            {
                part.Write?.Invoke(root);
            }
        }

        internal void Update()
        {
            if (!Running)
            {
                return;
            }

            for (int i = 0; i < parts.Count; i++)
            {
                Run(parts[i], parts[i].Update);
            }
        }

        internal void ClientUpdate()
        {
            for (int i = 0; i < parts.Count; i++)
            {
                Run(parts[i], parts[i].ClientUpdate);
            }
        }

        internal void Loading(ClientInfo client) => Each(p => p.Loading, loading => loading(client));

        internal void Joined(ClientInfo client) => Each(p => p.Joined, joined => joined(client));

        internal void Spawned(EntityPlayer player, RespawnType how) => Each(p => p.Spawned, spawned => spawned(player, how));

        internal void Killed(EntityAlive killed, EntityAlive killer) => Each(p => p.Killed, kill => kill(killed, killer));

        /// <summary>The world is gone: a server's saves a last time with <paramref name="save"/>, and everything is cleared.</summary>
        internal void Stop(Action save)
        {
            if (Running)
            {
                Each(p => p.Closing, closing => closing());
                save();
                Running = false;
            }

            Each(p => p.Stop, stop => stop());
        }

        private void Run(WorldPart part, Action update)
        {
            if (update == null)
            {
                return;
            }

            try
            {
                Perf.Run(part.Name, update);
            }
            catch (Exception e)
            {
                failed(part, e);
            }
        }

        private void Each<T>(Func<WorldPart, T> hook, Action<T> call)
        {
            foreach (WorldPart part in parts)
            {
                T action = hook(part);
                if (action == null)
                {
                    continue;
                }

                try
                {
                    call(action);
                }
                catch (Exception e)
                {
                    failed(part, e);
                }
            }
        }
    }
}
