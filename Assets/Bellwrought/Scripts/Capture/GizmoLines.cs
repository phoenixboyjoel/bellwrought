// Bellwrought.Capture — GL line batch drawn after a camera renders (RenderPipelineManager.endCameraRendering; URP has no
// OnRenderObject/OnPostRender). Used by the hitbox/root review cameras (Capture) and the F8 Frame Lab (Diagnostics).
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Capture
{
    public sealed class GizmoLines
    {
        private struct Line
        {
            public Vector3 A, B;
            public Color C;
        }

        private readonly List<Line> _lines = new List<Line>(1024);
        private Material _material;

        public int Count => _lines.Count;

        public void Clear()
        {
            _lines.Clear();
        }

        public void Add(Vector3 a, Vector3 b, Color c)
        {
            _lines.Add(new Line { A = a, B = b, C = c });
        }

        public void Cross(Vector3 p, float size, Color c)
        {
            Add(p - Vector3.right * size, p + Vector3.right * size, c);
            Add(p - Vector3.up * size, p + Vector3.up * size, c);
            Add(p - Vector3.forward * size, p + Vector3.forward * size, c);
        }

        public void Circle(Vector3 center, Vector3 normal, float radius, Color c, int segments = 24)
        {
            Vector3 n = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up;
            Vector3 t = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 b = Vector3.Cross(n, t);
            Vector3 prev = center + t * radius;
            for (int i = 1; i <= segments; i++)
            {
                float a = Mathf.PI * 2f * i / segments;
                Vector3 p = center + (t * Mathf.Cos(a) + b * Mathf.Sin(a)) * radius;
                Add(prev, p, c);
                prev = p;
            }
        }

        /// <summary>Wire capsule: end circles in three planes plus four longitudinal lines (enough to read overlap at 60 fps).</summary>
        public void Capsule(Capsule cap, Color c)
        {
            Vector3 axis = cap.B - cap.A;
            Vector3 dir = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.up;
            Vector3 t = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 b = Vector3.Cross(dir, t);
            Circle(cap.A, dir, cap.Radius, c, 16);
            Circle(cap.B, dir, cap.Radius, c, 16);
            Circle(cap.A, t, cap.Radius, c, 16);
            Circle(cap.B, t, cap.Radius, c, 16);
            Add(cap.A + t * cap.Radius, cap.B + t * cap.Radius, c);
            Add(cap.A - t * cap.Radius, cap.B - t * cap.Radius, c);
            Add(cap.A + b * cap.Radius, cap.B + b * cap.Radius, c);
            Add(cap.A - b * cap.Radius, cap.B - b * cap.Radius, c);
        }

        public void Polyline(List<Vector3> points, Color c)
        {
            for (int i = 1; i < points.Count; i++) Add(points[i - 1], points[i], c);
        }

        public void Arc(Vector3 center, float fromDeg, float toDeg, float radius, Color c, int segments = 12)
        {
            Vector3 prev = center + Quaternion.Euler(0f, fromDeg, 0f) * Vector3.forward * radius;
            Add(center, prev, c);
            for (int i = 1; i <= segments; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, (float)i / segments);
                Vector3 p = center + Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius;
                Add(prev, p, c);
                prev = p;
            }
            Add(center, prev, c);
        }

        /// <summary>Immediate-mode draw of every line in world space; call from endCameraRendering.</summary>
        public void Render()
        {
            if (_lines.Count == 0) return;
            if (_material == null)
            {
                Shader shader = Shader.Find("Hidden/Internal-Colored");
                if (shader == null) return;
                _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                _material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                _material.SetInt("_ZWrite", 0);
                _material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            }
            _material.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.LINES);
            for (int i = 0; i < _lines.Count; i++)
            {
                Line l = _lines[i];
                GL.Color(l.C);
                GL.Vertex(l.A);
                GL.Vertex(l.B);
            }
            GL.End();
            GL.PopMatrix();
        }

        public void Dispose()
        {
            if (_material != null) Object.Destroy(_material);
            _material = null;
            _lines.Clear();
        }
    }
}
