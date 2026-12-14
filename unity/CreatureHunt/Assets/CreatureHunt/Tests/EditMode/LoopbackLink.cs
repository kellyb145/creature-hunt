using System;
using System.Collections.Generic;
using CreatureHunt.Core;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// Two ends of a pretend link. Like the real one, a message sent while nobody is connected is lost without an error,
    /// messages arrive whole and in order, and anything already queued stays queued when the link drops.
    /// </summary>
    public sealed class LoopbackNetwork
    {
        public LoopbackLink A { get; }
        public LoopbackLink B { get; }
        public bool Connected { get; private set; }

        public LoopbackNetwork()
        {
            A = new LoopbackLink(this);
            B = new LoopbackLink(this);
        }

        public LoopbackLink Other(LoopbackLink link) => link == A ? B : A;

        public void Connect() => Connected = true;

        /// <summary>Both iPads see the link go down. With loseInFlight the messages not yet read are lost; without it they stay queued.</summary>
        public void Drop(bool loseInFlight)
        {
            Connected = false;
            if (loseInFlight) ClearQueues();
        }

        /// <summary>A short drop that only one iPad notices: its next PeerCount reads 0, then the link is back.</summary>
        public void Glitch(LoopbackLink noticing, bool loseInFlight)
        {
            noticing.ShowZeroOnce();
            if (loseInFlight) ClearQueues();
        }

        void ClearQueues()
        {
            A.ClearQueue();
            B.ClearQueue();
        }
    }

    public sealed class LoopbackLink : IPeerLink
    {
        readonly LoopbackNetwork network;
        readonly Queue<byte[]> inbox = new();
        readonly Dictionary<MessageKind, int> sent = new();
        bool showZeroOnce;

        public LoopbackLink(LoopbackNetwork network)
        {
            this.network = network;
        }

        public bool Started { get; private set; }

        /// <summary>When set, Send throws it.</summary>
        public Exception SendFailure { get; set; }

        /// <summary>When set, every message goes through it on the way to the other end.</summary>
        public Func<byte[], byte[]> Tamper { get; set; }

        public int Queued => inbox.Count;

        public int PeerCount
        {
            get
            {
                if (!network.Connected) return 0;
                if (showZeroOnce)
                {
                    showZeroOnce = false;
                    return 0;
                }
                return 1;
            }
        }

        public void Start() => Started = true;

        public void Stop() => Started = false;

        public void Send(byte[] data)
        {
            if (SendFailure != null) throw SendFailure;
            if (PeerMessages.TryGetKind(data, out MessageKind kind))
                sent[kind] = SentCount(kind) + 1;
            if (!network.Connected) return;
            byte[] delivered = Tamper != null ? Tamper(data) : data;
            network.Other(this).inbox.Enqueue((byte[])delivered.Clone());
        }

        public bool TryReceive(out byte[] data)
        {
            if (inbox.Count == 0)
            {
                data = null;
                return false;
            }
            data = inbox.Dequeue();
            return true;
        }

        /// <summary>Puts a message straight into this end's queue, as if the other iPad had sent it.</summary>
        public void Deliver(byte[] data) => inbox.Enqueue(data);

        public int SentCount(MessageKind kind) => sent.TryGetValue(kind, out int count) ? count : 0;

        internal void ClearQueue() => inbox.Clear();

        internal void ShowZeroOnce() => showZeroOnce = true;
    }
}
