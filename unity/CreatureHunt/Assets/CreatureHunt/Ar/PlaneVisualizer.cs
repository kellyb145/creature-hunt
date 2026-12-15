using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace CreatureHunt.Ar
{
    /// <summary>Colors a plane by what iPadOS thinks it is and writes the label on it, so the tester can see what was recognized.</summary>
    [RequireComponent(typeof(ARPlane), typeof(MeshRenderer))]
    public sealed class PlaneVisualizer : MonoBehaviour
    {
        static readonly Color Floor = new Color(0.2f, 0.8f, 0.3f, 0.4f);
        static readonly Color Table = new Color(1f, 0.6f, 0.1f, 0.5f);
        static readonly Color Seat = new Color(0.7f, 0.3f, 0.9f, 0.5f);
        static readonly Color Wall = new Color(0.2f, 0.5f, 1f, 0.4f);
        static readonly Color Other = new Color(0.7f, 0.7f, 0.7f, 0.3f);

        ARPlane plane;
        Material material;
        TextMesh text;
        string shown;

        void Awake()
        {
            plane = GetComponent<ARPlane>();
            material = GetComponent<MeshRenderer>().material;

            var textObject = new GameObject("Label", typeof(TextMesh), typeof(MeshRenderer));
            textObject.transform.SetParent(transform, false);
            text = textObject.GetComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            textObject.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            text.fontSize = 64;
            text.characterSize = 0.01f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Color.white;
        }

        void Update()
        {
            string label = PlaneLabels.Classify(plane.classifications);
            if (label != shown)
            {
                shown = label;
                material.color = ColorFor(label);
                text.text = label;
            }

            text.transform.position = plane.center + plane.normal * 0.02f;
            Camera camera = Camera.main;
            if (camera != null)
                text.transform.rotation = Quaternion.LookRotation(text.transform.position - camera.transform.position);
        }

        static Color ColorFor(string label)
        {
            switch (label)
            {
                case PlaneLabels.Floor: return Floor;
                case PlaneLabels.Table: return Table;
                case PlaneLabels.Seat: return Seat;
                case PlaneLabels.Wall: return Wall;
                default: return Other;
            }
        }
    }
}
