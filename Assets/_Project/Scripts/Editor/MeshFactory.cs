using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Procedural meshes for props that Godot built from primitive meshes
    /// (CylinderMesh / TorusMesh / BoxMesh / SphereMesh), saved as .asset files.
    /// </summary>
    public static class MeshFactory
    {
        public const string MeshFolder = "Assets/_Project/Art/Meshes/Props";

        public static Mesh CreateOrUpdateCylinder(string assetName, float radiusTop, float radiusBottom, float height, int segments)
        {
            ProjectConfigurator.EnsureFolder(MeshFolder);
            string path = MeshFolder + "/" + assetName + ".asset";
            Mesh mesh = LoadOrCreateMesh(path);

            float half = height * 0.5f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            // Side wall (Y axis from -half to +half).
            float slope = (radiusBottom - radiusTop) / Mathf.Max(height, 1e-5f);
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float angle = t * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                Vector3 normal = new Vector3(cos, slope, sin).normalized;
                vertices.Add(new Vector3(cos * radiusBottom, -half, sin * radiusBottom));
                vertices.Add(new Vector3(cos * radiusTop, half, sin * radiusTop));
                normals.Add(normal);
                normals.Add(normal);
                uvs.Add(new Vector2(t, 0f));
                uvs.Add(new Vector2(t, 1f));
            }

            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(c); triangles.Add(b); triangles.Add(d);
            }

            // Bottom cap (-Y, faces down).
            int bottomCenter = vertices.Count;
            vertices.Add(new Vector3(0f, -half, 0f));
            normals.Add(Vector3.down);
            uvs.Add(new Vector2(0.5f, 0.5f));
            int bottomRing = vertices.Count;
            for (int i = 0; i < segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                vertices.Add(new Vector3(cos * radiusBottom, -half, sin * radiusBottom));
                normals.Add(Vector3.down);
                uvs.Add(new Vector2(0.5f + cos * 0.5f, 0.5f + sin * 0.5f));
            }

            for (int i = 0; i < segments; i++)
            {
                triangles.Add(bottomCenter);
                triangles.Add(bottomRing + (i + 1) % segments);
                triangles.Add(bottomRing + i);
            }

            // Top cap (+Y, faces up).
            int topCenter = vertices.Count;
            vertices.Add(new Vector3(0f, half, 0f));
            normals.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0.5f));
            int topRing = vertices.Count;
            for (int i = 0; i < segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                vertices.Add(new Vector3(cos * radiusTop, half, sin * radiusTop));
                normals.Add(Vector3.up);
                uvs.Add(new Vector2(0.5f + cos * 0.5f, 0.5f + sin * 0.5f));
            }

            for (int i = 0; i < segments; i++)
            {
                triangles.Add(topCenter);
                triangles.Add(topRing + i);
                triangles.Add(topRing + (i + 1) % segments);
            }

            ApplyMesh(mesh, vertices, normals, uvs, triangles);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        public static Mesh CreateOrUpdateTorus(string assetName, float innerRadius, float outerRadius, int majorSegments, int minorSegments)
        {
            ProjectConfigurator.EnsureFolder(MeshFolder);
            string path = MeshFolder + "/" + assetName + ".asset";
            Mesh mesh = LoadOrCreateMesh(path);

            float ringRadius = (innerRadius + outerRadius) * 0.5f;
            float tubeRadius = (outerRadius - innerRadius) * 0.5f;

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            for (int i = 0; i <= majorSegments; i++)
            {
                float u = i / (float)majorSegments;
                float theta = u * Mathf.PI * 2f;
                float cosTheta = Mathf.Cos(theta);
                float sinTheta = Mathf.Sin(theta);
                for (int j = 0; j <= minorSegments; j++)
                {
                    float v = j / (float)minorSegments;
                    float phi = v * Mathf.PI * 2f;
                    float cosPhi = Mathf.Cos(phi);
                    float sinPhi = Mathf.Sin(phi);
                    float radius = ringRadius + tubeRadius * cosPhi;
                    vertices.Add(new Vector3(radius * cosTheta, tubeRadius * sinPhi, radius * sinTheta));
                    normals.Add(new Vector3(cosPhi * cosTheta, sinPhi, cosPhi * sinTheta));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = minorSegments + 1;
            for (int i = 0; i < majorSegments; i++)
            {
                for (int j = 0; j < minorSegments; j++)
                {
                    int a = i * stride + j;
                    int b = a + stride;
                    int c = b + 1;
                    int d = a + 1;
                    triangles.Add(a); triangles.Add(d); triangles.Add(b);
                    triangles.Add(b); triangles.Add(d); triangles.Add(c);
                }
            }

            ApplyMesh(mesh, vertices, normals, uvs, triangles);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>Flat 1 m grid (XZ plane, Y = 0) of thin quads for scale checks.</summary>
        public static Mesh CreateOrUpdateGrid(string assetName, float size, float cell, float lineWidth)
        {
            ProjectConfigurator.EnsureFolder(MeshFolder);
            string path = MeshFolder + "/" + assetName + ".asset";
            Mesh mesh = LoadOrCreateMesh(path);

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            float half = size * 0.5f;
            float halfLine = lineWidth * 0.5f;

            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                for (int i = 0; i < 4; i++)
                {
                    normals.Add(Vector3.up);
                    uvs.Add(Vector2.zero);
                }

                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
                triangles.Add(start); triangles.Add(start + 3); triangles.Add(start + 2);
            }

            int steps = Mathf.RoundToInt(size / cell);
            for (int i = 0; i <= steps; i++)
            {
                float p = -half + i * cell;
                AddQuad(new Vector3(p - halfLine, 0f, -half), new Vector3(p + halfLine, 0f, -half), new Vector3(p + halfLine, 0f, half), new Vector3(p - halfLine, 0f, half));
                AddQuad(new Vector3(-half, 0f, p - halfLine), new Vector3(half, 0f, p - halfLine), new Vector3(half, 0f, p + halfLine), new Vector3(-half, 0f, p + halfLine));
            }

            ApplyMesh(mesh, vertices, normals, uvs, triangles);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Mesh LoadOrCreateMesh(string assetPath)
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(mesh, assetPath);
            }
            else
            {
                mesh.Clear();
            }

            return mesh;
        }

        private static void ApplyMesh(Mesh mesh, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles)
        {
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
        }
    }
}
