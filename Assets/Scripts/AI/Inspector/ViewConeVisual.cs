using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// In-game visual of the inspector's view cone: a flat translucent fan on the floor so the player
    /// can see what the inspector is looking at. (The Scene-view gizmo shows the same cone.)
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ViewConeVisual : MonoBehaviour
    {
        public InspectorAI inspector;
        public int segments = 40;
        public Color normalColor = new Color(1f, 0.9f, 0.2f, 0.22f);
        public Color alertColor = new Color(1f, 0.2f, 0.15f, 0.35f);
        public Color distractedColor = new Color(0.4f, 0.7f, 1f, 0.15f);

        Mesh mesh;
        Material material;
        Vector3[] verts;

        void Awake()
        {
            mesh = new Mesh { name = "ViewCone" };
            GetComponent<MeshFilter>().mesh = mesh;
            material = GetComponent<MeshRenderer>().material;
            Build();
        }

        /// <summary>
        /// Every frame each ray of the fan is shortened to where it hits a wall or tall furniture, so the
        /// visual shows exactly what the inspector's line-of-sight test allows him to see.
        /// </summary>
        void LateUpdate()
        {
            if (inspector == null || verts == null) return;
            float half = inspector.viewHalfAngle;
            float dist = inspector.viewDistance;
            Vector3 eye = inspector.transform.position + Vector3.up * inspector.eyeHeight;

            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Lerp(-half, half, i / (float)segments) * Mathf.Deg2Rad;
                Vector3 localDir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 worldDir = inspector.transform.TransformDirection(localDir);
                RaycastHit hit;
                float d = Physics.Raycast(eye, worldDir, out hit, dist, inspector.sightBlockers, QueryTriggerInteraction.Ignore)
                    ? hit.distance : dist;
                verts[i + 1] = localDir * d;
            }
            mesh.vertices = verts;
            mesh.RecalculateBounds();
        }

        /// <summary>Builds a triangle fan matching the inspector's view angle and distance.</summary>
        void Build()
        {
            float half = inspector != null ? inspector.viewHalfAngle : 40f;
            float dist = inspector != null ? inspector.viewDistance : 6f;

            verts = new Vector3[segments + 2];
            var tris = new int[segments * 3];
            verts[0] = Vector3.zero;
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Lerp(-half, half, i / (float)segments) * Mathf.Deg2Rad;
                verts[i + 1] = new Vector3(Mathf.Sin(a) * dist, 0f, Mathf.Cos(a) * dist);
            }
            for (int i = 0; i < segments; i++)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = i + 2;
            }
            mesh.Clear();
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
        }

        void Update()
        {
            if (inspector == null || material == null) return;
            Color c = inspector.IsDistracted ? distractedColor : inspector.Target != null ? alertColor : normalColor;
            material.SetColor("_BaseColor", c);
        }
    }
}
