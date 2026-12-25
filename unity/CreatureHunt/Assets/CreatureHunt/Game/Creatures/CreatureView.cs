using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>One creature as seen in the room. Props and proper movement come later; for now a find makes it hop.</summary>
    public sealed class CreatureView : MonoBehaviour
    {
        const float HopSeconds = 1f;
        const float HopMeters = 0.15f;

        Material material;
        GameObject body;
        MeshRenderer bodyRenderer;
        float hopLeft;

        public int CreatureId { get; private set; }
        public Bounds Bounds => bodyRenderer.bounds;

        public static CreatureView Make(Transform space, Material material)
        {
            var holder = new GameObject("Creature");
            holder.transform.SetParent(space, false);
            CreatureView view = holder.AddComponent<CreatureView>();
            view.material = material;
            return view;
        }

        public void Show(HiddenCreature creature)
        {
            RemoveBody();
            CreatureId = creature.Id;
            RoomSpace.Place(transform, creature.Pose);
            transform.localScale = Vector3.one * creature.Scale;
            body = PlaceholderCreature.Build(creature.Species);
            body.transform.SetParent(transform, false);
            bodyRenderer = body.GetComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = material;
            hopLeft = 0;
        }

        public void Hop() => hopLeft = HopSeconds;

        void Update()
        {
            if (hopLeft <= 0 || body == null)
                return;
            hopLeft = Mathf.Max(0, hopLeft - Time.deltaTime);
            float part = 1 - hopLeft / HopSeconds;
            body.transform.localPosition = new Vector3(0, HopMeters * Mathf.Abs(Mathf.Sin(part * 2 * Mathf.PI)), 0);
            body.transform.localRotation = Quaternion.Euler(0, 360 * part, 0);
        }

        void OnDestroy() => RemoveBody();

        // The mesh was made for this creature only, and Unity does not clear it away by itself.
        void RemoveBody()
        {
            if (body == null)
                return;
            Destroy(body.GetComponent<MeshFilter>().sharedMesh);
            Destroy(body);
            body = null;
        }
    }
}
