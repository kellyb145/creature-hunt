using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>
    /// One creature in its hiding place, with its prop. Everything it will need is made when it is shown for the first time,
    /// and nothing during play.
    /// </summary>
    public sealed class CreatureView : MonoBehaviour
    {
        /// <summary>A prop goes down in this time. With the hop it is just as long as HuntGame waits before a trick.</summary>
        public const float OpenSeconds = 0.25f;

        const float PeekAtLeast = 6, PeekAtMost = 10;

        CreatureFactory factory;
        ICreatureBody body;
        PropView prop;
        Sparkles sparkles;
        CreatureMotion motion;
        bool isFound;
        float open;
        float untilPeek;
        int peeks;

        public int CreatureId { get; private set; }
        public Move Move => motion.Move;
        internal PropView Prop => prop;
        internal GameObject BodyRoot => body.Root;

        /// <summary>What a finger can touch: the creature, and its prop until that has gone down.</summary>
        public Bounds Bounds
        {
            get
            {
                Bounds bounds = InWorld(body.Bounds);
                if (prop != null && !isFound)
                    bounds.Encapsulate(InWorld(prop.Bounds));
                return bounds;
            }
        }

        /// <summary>Tells where the child is, in the world. A creature that was found turns to face there.</summary>
        public void TellChildAt(Vector3 place)
        {
            Vector3 way = transform.InverseTransformPoint(place);
            if (motion != null && new Vector2(way.x, way.z).sqrMagnitude > 1e-4f)
                motion.ChildAt = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }

        public static CreatureView Make(Transform space, CreatureFactory factory)
        {
            var holder = new GameObject("Creature");
            holder.transform.SetParent(space, false);
            CreatureView view = holder.AddComponent<CreatureView>();
            view.factory = factory;
            return view;
        }

        public void Show(HiddenCreature creature)
        {
            Remove();
            CreatureId = creature.Id;
            RoomSpace.Place(transform, creature.Pose);
            transform.localScale = Vector3.one * creature.Scale;
            body = factory.Make(creature.Species);
            body.Root.transform.SetParent(transform, false);
            prop = factory.MakeProp(creature.Prop);
            if (prop != null)
                prop.Root.transform.SetParent(transform, false);
            body.HasShadow = prop == null;
            sparkles = new Sparkles(factory.Material);
            sparkles.Root.transform.SetParent(transform, false);

            motion = new CreatureMotion(creature.Id);
            isFound = creature.IsFound;
            open = isFound ? 1 : 0;
            peeks = 0;
            untilPeek = NextPeek();
            Tick(0);
        }

        /// <summary>The prop goes down, and then the creature hops, spins once and sparkles.</summary>
        public void PlayFound()
        {
            if (isFound)
                return;
            isFound = true;
            if (prop == null)
                Cheer();
        }

        public void PlayTrick()
        {
            // While its prop is still going down the big hop is yet to come.
            if (open >= 1 || prop == null)
                motion.Play(Move.Trick);
        }

        public void PlayTooFar()
        {
            if (!isFound)
                motion.Play(Move.TooFar);
        }

        /// <summary>Dances on the spot from now on, once it has done what it is doing.</summary>
        public void PlayDance() => motion.DanceWhenDone();

        void Cheer()
        {
            open = 1;
            motion.Play(Move.Found);
            sparkles.Play();
        }

        void Update() => Tick(Time.deltaTime);

        internal void Tick(float seconds)
        {
            if (body == null)
                return;
            motion.Tick(seconds);
            if (isFound && open < 1)
            {
                open = Mathf.Min(1, open + seconds / OpenSeconds);
                if (open >= 1)
                    Cheer();
            }
            else if (!isFound && prop != null)
            {
                untilPeek -= seconds;
                if (untilPeek <= 0 && motion.Move == Move.Idle)
                {
                    motion.Play(Move.Peek);
                    untilPeek = NextPeek();
                }
            }
            sparkles.Tick(seconds);
            body.Show(motion);
            prop?.Show(open, motion);
        }

        // From 6 to 10 seconds, and different for each creature, so that they do not all come up at once.
        float NextPeek() => Mathf.Lerp(PeekAtLeast, PeekAtMost, (CreatureId * 0.618f + peeks++ * 0.382f) % 1);

        Bounds InWorld(Bounds local)
        {
            var bounds = new Bounds(transform.TransformPoint(local.center), Vector3.zero);
            for (int corner = 0; corner < 8; corner++)
                bounds.Encapsulate(transform.TransformPoint(local.center + Vector3.Scale(local.extents,
                    new Vector3((corner & 1) * 2 - 1, (corner >> 1 & 1) * 2 - 1, (corner >> 2 & 1) * 2 - 1))));
            return bounds;
        }

        void OnDestroy() => Remove();

        internal void Remove()
        {
            if (body == null)
                return;
            sparkles.Dispose();
            Clear.Away(sparkles.Root);
            Clear.Away(body.Root);
            if (prop != null)
                Clear.Away(prop.Root);
            body = null;
            prop = null;
        }
    }
}
