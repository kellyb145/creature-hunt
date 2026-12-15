using CreatureHunt.Core;
#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.iOS.Multipeer;
using UnityEngine;
#endif

namespace CreatureHunt.Ar
{
    /// <summary>
    /// The link to the other iPad, through Unity's Multipeer sample. There is one MCSession for the whole app, because the
    /// native side keeps its state in file-level variables. Everything that decides something is in PeerLinkRules and
    /// InboxReader; this class only passes calls through.
    /// </summary>
    public sealed class MultipeerLink : IPeerLink
    {
#if UNITY_IOS && !UNITY_EDITOR
        // Our own function (Plugins/iOS/CreatureHuntMultipeer.m). The sample's one passes a send mode that is not what C# means.
        [DllImport("__Internal", EntryPoint = "CreatureHunt_sendReliable")]
        static extern NSError SendReliable(MCSession self, NSData data);

        MCSession session;
        InboxReader inbox;
        bool started;

        public int PeerCount => started ? session.ConnectedPeerCount : 0;

        public void Start()
        {
            if (started)
            {
                // Already running: keep the connection, but nothing queued from the last conversation is for the next one.
                inbox.Drain();
                return;
            }
            session = new MCSession(PeerLinkRules.NewPeerName(), PeerLinkRules.ServiceType);
            session.Enabled = true;
            inbox = new InboxReader(() => session.ReceivedDataQueueSize, DequeueCopy);
            started = true;
        }

        public void Stop()
        {
            if (!started)
                return;
            started = false;
            session.Enabled = false;
            session.Dispose();
        }

        public void Send(byte[] data)
        {
            PeerLinkRules.RunSend(() =>
            {
                if (!started)
                    return;
                using (var native = new NativeArray<byte>(data, Allocator.Persistent))
                {
                    NSData nsData = NSData.CreateWithBytes(native.Slice());
                    try
                    {
                        using (NSError error = SendReliable(session, nsData))
                        {
                            if (error.Valid)
                                throw error.ToException();
                        }
                    }
                    finally
                    {
                        nsData.Dispose();
                    }
                }
            });
        }

        public bool TryReceive(out byte[] data)
        {
            if (!started)
            {
                data = null;
                return false;
            }
            return inbox.TryReceive(out data);
        }

        // Copies one message into managed memory and releases the native copy.
        byte[] DequeueCopy()
        {
            NSData native = session.DequeueReceivedData();
            if (!native.Created)
                return null;
            try
            {
                return native.Bytes.ToArray();
            }
            catch (Exception failure)
            {
                Debug.LogWarning("A message from the other iPad could not be read and was skipped: " + failure.Message);
                return null;
            }
            finally
            {
                native.Dispose();
            }
        }
#else
        public int PeerCount => 0;

        public void Start()
        {
        }

        public void Stop()
        {
        }

        public void Send(byte[] data)
        {
            // Nobody can be connected away from an iPad, so there is nobody to send to.
        }

        public bool TryReceive(out byte[] data)
        {
            data = null;
            return false;
        }
#endif

        /// <summary>True when more than one other iPad is connected. The screen says so, because the bare test is meant for two.</summary>
        public bool MoreThanTwoNearby => PeerLinkRules.MoreThanTwoNearby(PeerCount);
    }
}
