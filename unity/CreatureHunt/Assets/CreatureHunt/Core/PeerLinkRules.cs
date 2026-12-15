using System;
using System.IO;

namespace CreatureHunt.Core
{
    /// <summary>The decisions in the iPad link that do not need an iPad to test.</summary>
    public static class PeerLinkRules
    {
        /// <summary>Matches the Bonjour entries in Info.plist: _creature-hunt._tcp and _creature-hunt._udp.</summary>
        public const string ServiceType = "creature-hunt";

        public static bool MoreThanTwoNearby(int connectedPeers) => connectedPeers > 1;

        /// <summary>A random name for this run. The device's own name is the owner's name, so it is never used.</summary>
        public static string NewPeerName() => "ipad-" + Guid.NewGuid().ToString("N").Substring(0, 12);

        /// <summary>Runs a send. IPeerLink promises IOException for every failure, so whatever else goes wrong is wrapped.</summary>
        public static void RunSend(Action send)
        {
            try
            {
                send();
            }
            catch (IOException)
            {
                throw;
            }
            catch (Exception failure)
            {
                throw new IOException("Sending to the other iPad failed: " + failure.Message, failure);
            }
        }
    }

    /// <summary>
    /// Reads from the native queue. Asking an empty queue for data is a crash on the iPad, so the size is always checked first.
    /// </summary>
    public sealed class InboxReader
    {
        readonly Func<int> queueSize;
        readonly Func<byte[]> dequeue;

        public InboxReader(Func<int> queueSize, Func<byte[]> dequeue)
        {
            this.queueSize = queueSize ?? throw new ArgumentNullException(nameof(queueSize));
            this.dequeue = dequeue ?? throw new ArgumentNullException(nameof(dequeue));
        }

        public bool TryReceive(out byte[] data)
        {
            data = null;
            if (queueSize() <= 0)
                return false;
            data = dequeue();
            return data != null;
        }

        /// <summary>Throws away what is queued now, and nothing that arrives later.</summary>
        public void Drain()
        {
            int waiting = queueSize();
            for (int i = 0; i < waiting; i++)
                dequeue();
        }
    }
}
