using System;
using System.Collections.Generic;

namespace CreatureHunt.Core
{
    /// <summary>
    /// Holds work that arrives on another thread, such as ARKit's callbacks, until the main thread runs it. Unity objects
    /// may only be touched from the main thread.
    /// </summary>
    public sealed class MainThreadQueue
    {
        readonly Queue<Action> waiting = new Queue<Action>();

        /// <summary>Safe from any thread.</summary>
        public void Post(Action action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));
            lock (waiting)
                waiting.Enqueue(action);
        }

        /// <summary>Runs everything posted so far, in order, on the calling thread. Gives how many ran.</summary>
        public int RunAll()
        {
            int ran = 0;
            while (true)
            {
                Action next;
                lock (waiting)
                {
                    if (waiting.Count == 0)
                        return ran;
                    next = waiting.Dequeue();
                }
                next();
                ran++;
            }
        }
    }
}
