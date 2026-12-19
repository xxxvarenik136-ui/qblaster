using System.Collections.Generic;
using UnityEngine;

namespace QBLASTER.Effects
{
    /// <summary>
    /// Shared runtime meshes for pooled effects (unit quad, unit-diameter sphere, Z-aligned cones).
    /// Created once and reused by every pooled object instead of instantiating Unity primitives per effect.
    /// </summary>
    internal static class EffectMeshes
    {
        private static Mesh _quad;
        private static Mesh _sphere;
        private static readonly Dictionary<string, Mesh> _cones = new Dictionary<string, Mesh>();

        /// <summary>Unit quad in the XY plane, UV 0..1, +Z normal, renderable double-sided by effect materials.</summary>
        public static Mesh Quad
        {
            get
            {
                if (_quad == null)
                {
                    _quad = BuildQuad();
                }

                return _quad;
            }
        }

        /// <summary>Unit-diameter sphere (radius 0.5): scale by 2*radius to get a sphere of that radius.</summary>
        public static Mesh Sphere
        {
            get
            {
                if (_sphere == null)
                {
                    _sphere = BuildSphere(16, 8);
                }

                return _sphere;
            }
        }

        /// <summary>
        /// Cone/frustum along +Z: radius <paramref name="bottomRadius"/> at z=0, radius 0 at z=<paramref name="height"/>.
        /// Mirrors the Godot CylinderMesh (top_radius=0) mounted on the tracer trail.
        /// </summary>
        public static Mesh Cone(float bottomRadius, float height, int radialSegments = 10)
        {
            string key = $"{bottomRadius:0.####}|{height:0.####}|{radialSegments}";
            if (!_cones.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                mesh = BuildCone(bottomRadius, height, radialSegments);
                _cones[key] = mesh;
            }

            return mesh;
        }

        private static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "EffectQuad" };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            });
            mesh.SetUVs(0, new List<Vector2>
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            });
            mesh.SetNormals(new List<Vector3>
            {
                Vector3.forward,
                Vector3.forward,
                Vector3.forward,
                Vector3.forward,
            });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSphere(int segments, int rings)
        {
            var mesh = new Mesh { name = "EffectSphere" };
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            // Top to bottom latitude rings (poles included as duplicated ring vertices).
            for (int ring = 0; ring <= rings; ring++)
            {
                float v = ring / (float)rings;
                float phi = v * Mathf.PI;
                float y = Mathf.Cos(phi) * 0.5f;
                float radius = Mathf.Sin(phi) * 0.5f;
                for (int segment = 0; segment <= segments; segment++)
                {
                    float u = segment / (float)segments;
                    float theta = u * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(theta) * radius, y, Mathf.Sin(theta) * radius));
                    uvs.Add(new Vector2(u, 1f - v));
                }
            }

            int stride = segments + 1;
            for (int ring = 0; ring < rings; ring++)
            {
                for (int segment = 0; segment < segments; segment++)
                {
                    int a = ring * stride + segment;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    triangles.Add(a);
                    triangles.Add(c);
                    triangles.Add(b);
                    triangles.Add(b);
                    triangles.Add(c);
                    triangles.Add(d);
                }
            }

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCone(float bottomRadius, float height, int radialSegments)
        {
            int segments = Mathf.Max(3, radialSegments);
            var mesh = new Mesh { name = $"EffectCone_{bottomRadius:0.###}_{height:0.###}" };
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float angle = u * Mathf.PI * 2f;
                vertices.Add(new Vector3(Mathf.Cos(angle) * bottomRadius, Mathf.Sin(angle) * bottomRadius, 0f));
                uvs.Add(new Vector2(u, 0f));
            }

            int tipIndex = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, height));
            uvs.Add(new Vector2(0.5f, 1f));

            for (int i = 0; i < segments; i++)
            {
                triangles.Add(i);
                triangles.Add(tipIndex);
                triangles.Add(i + 1);
            }

            // Base cap at z = 0.
            int baseCenterIndex = vertices.Count;
            vertices.Add(Vector3.zero);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < segments; i++)
            {
                triangles.Add(baseCenterIndex);
                triangles.Add(i + 1);
                triangles.Add(i);
            }

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
