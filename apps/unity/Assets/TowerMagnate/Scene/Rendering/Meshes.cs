using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The two meshes every instance draws with. Both span 0 to 1 on each axis; the vertex shader
    /// stretches them to the instance. The cube's first UV channel holds the face id in x
    /// (BoxInstance.FaceFront to FaceBottom) and the position on the face in z and w.
    /// </summary>
    public static class Meshes
    {
        /// <summary>Corners of each face in the order front, back, left, right, top, bottom, clockwise as seen from outside.</summary>
        static readonly Vector3[][] Faces =
        {
            new[] { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0) },
            new[] { new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1) },
            new[] { new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 0), new Vector3(0, 0, 0) },
            new[] { new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(1, 0, 1) },
            new[] { new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0) },
            new[] { new Vector3(0, 0, 1), new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1) },
        };

        static readonly Vector3[] Normals =
        {
            Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.up, Vector3.down,
        };

        static readonly Vector2[] Corners = { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };

        /// <summary>A unit cube with 24 vertices, outward normals and the face id of every vertex.</summary>
        public static Mesh UnitCube()
        {
            var vertices = new Vector3[24];
            var normals = new Vector3[24];
            var uvs = new Vector4[24];
            var indices = new int[36];
            for (var face = 0; face < Faces.Length; face++)
            {
                for (var corner = 0; corner < 4; corner++)
                {
                    var vertex = face * 4 + corner;
                    vertices[vertex] = Faces[face][corner];
                    normals[vertex] = Normals[face];
                    uvs[vertex] = new Vector4(face, 0f, Corners[corner].x, Corners[corner].y);
                }
                var first = face * 4;
                var at = face * 6;
                indices[at] = first;
                indices[at + 1] = first + 1;
                indices[at + 2] = first + 2;
                indices[at + 3] = first;
                indices[at + 4] = first + 2;
                indices[at + 5] = first + 3;
            }
            var mesh = new Mesh { name = "TowerUnitCube" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0);
            mesh.bounds = new Bounds(new Vector3(0.5f, 0.5f, 0.5f), Vector3.one);
            mesh.UploadMeshData(false);
            return mesh;
        }

        /// <summary>A unit quad in the z = 0 plane facing -z, UV 0 to 1.</summary>
        public static Mesh UnitQuad()
        {
            var mesh = new Mesh { name = "TowerUnitQuad" };
            mesh.SetVertices(Faces[BoxInstance.FaceFront]);
            mesh.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            mesh.SetUVs(0, Corners);
            mesh.SetIndices(new[] { 0, 1, 2, 0, 2, 3 }, MeshTopology.Triangles, 0);
            mesh.bounds = new Bounds(new Vector3(0.5f, 0.5f, 0f), new Vector3(1f, 1f, 0f));
            mesh.UploadMeshData(false);
            return mesh;
        }
    }
}
