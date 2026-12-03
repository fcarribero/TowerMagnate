using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The ground: a plane at y = 0 from the sidewalk (z = -8) to the nearest skyline plane (z = 120),
    /// with a hole over each basement run of level -1 in the tower's depth (z = 0 to 3), so the basement
    /// shows as a cut-away from above. Past z = 120 the city planes reach below y = 0 (CityRenderer), so
    /// no grass shows between them. One mesh, rebuilt only when the row of level -1 changes. Unlit, with
    /// the light of the sky phase given by SceneLighting as a color multiplier.
    /// </summary>
    public sealed class GroundRenderer : MonoBehaviour
    {
        public const float SidewalkZ = -8f;
        public const float FarZ = CityRenderer.NearestPlaneZ;
        /// <summary>Wide enough that the far edge of the plane stays out of view at every zoom.</summary>
        const float MinX = -1000f;
        const float MaxX = WorldMap.Columns + 1000f;
        const float EdgeWidth = StructurePlan.EdgeWidth * WorldMap.ArtPixel;

        /// <summary>The sidewalk, the mid tone of the floor art.</summary>
        public static readonly Color SidewalkColor = new Color32(0x7b, 0x7a, 0x86, 0xff);
        /// <summary>The grass on top of the soil art.</summary>
        public static readonly Color GrassColor = new Color32(0x4f, 0x8a, 0x3e, 0xff);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int> sidewalk = new List<int>();
        readonly List<int> grass = new List<int>();
        readonly List<(float from, float to)> holes = new List<(float from, float to)>();

        Mesh? mesh;
        Material? sidewalkMaterial;
        Material? grassMaterial;
        string? basementRow;
        bool built;

        /// <summary>Test hook: how many times the mesh was built.</summary>
        public int BuildCount { get; private set; }

        public static GroundRenderer Create()
        {
            var holder = new GameObject("Ground");
            var ground = holder.AddComponent<GroundRenderer>();
            ground.mesh = new Mesh { name = "Ground" };
            ground.sidewalkMaterial = MakeMaterial(SidewalkColor);
            ground.grassMaterial = MakeMaterial(GrassColor);
            holder.AddComponent<MeshFilter>().sharedMesh = ground.mesh;
            var meshRenderer = holder.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterials = new[] { ground.sidewalkMaterial, ground.grassMaterial };
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            ground.Rebuild(null);
            return ground;
        }

        static Material MakeMaterial(Color color)
        {
            const string name = "Universal Render Pipeline/Unlit";
            var shader = Shader.Find(name) ?? throw new InvalidOperationException("Shader " + name + " is missing");
            var material = new Material(shader) { name = "Ground" };
            material.SetColor(BaseColorId, color);
            return material;
        }

        /// <summary>Multiplies the ground's colors by a linear light color (SceneLighting, when the sky phase changes).</summary>
        public void Light(Color linearLight)
        {
            if (sidewalkMaterial == null || grassMaterial == null) return;
            sidewalkMaterial.SetColor(BaseColorId, Lit(SidewalkColor, linearLight));
            grassMaterial.SetColor(BaseColorId, Lit(GrassColor, linearLight));
        }

        static Color Lit(Color color, Color linearLight)
        {
            var linear = color.linear;
            return new Color(linear.r * linearLight.r, linear.g * linearLight.g, linear.b * linearLight.b, 1f).gamma;
        }

        /// <summary>Rebuilds the mesh when the basement row under the ground changed.</summary>
        public void Apply(LayoutSnapshot? layout)
        {
            var row = layout?.Rows[WorldMap.LevelIndex(-1)]?.Cells;
            // By value: every layout version builds new row strings, and most builds leave this row alone.
            if (built && string.Equals(row, basementRow, StringComparison.Ordinal)) return;
            Rebuild(row);
        }

        void Rebuild(string? row)
        {
            basementRow = row;
            built = true;
            BuildCount++;
            holes.Clear();
            if (row != null)
            {
                var column = 0;
                while (column < row.Length)
                {
                    if (row[column] == '.')
                    {
                        column++;
                        continue;
                    }
                    var end = column;
                    while (end + 1 < row.Length && row[end + 1] != '.') end++;
                    holes.Add((column - EdgeWidth, end + 1 + EdgeWidth));
                    column = end + 1;
                }
            }

            vertices.Clear();
            sidewalk.Clear();
            grass.Clear();
            Rectangle(MinX, MaxX, SidewalkZ, StructureGeometry.FrontZ, sidewalk);
            var x = MinX;
            foreach (var (from, to) in holes)
            {
                Rectangle(x, from, StructureGeometry.FrontZ, StructureGeometry.BackZ, grass);
                x = to;
            }
            Rectangle(x, MaxX, StructureGeometry.FrontZ, StructureGeometry.BackZ, grass);
            Rectangle(MinX, MaxX, StructureGeometry.BackZ, FarZ, grass);

            var target = mesh!;
            target.Clear();
            target.subMeshCount = 2;
            target.SetVertices(vertices);
            target.SetTriangles(sidewalk, 0);
            target.SetTriangles(grass, 1);
            var normals = new Vector3[vertices.Count];
            for (var i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            target.SetNormals(normals);
            target.RecalculateBounds();
        }

        /// <summary>A rectangle at y = 0 facing up.</summary>
        void Rectangle(float x0, float x1, float z0, float z1, List<int> triangles)
        {
            if (x1 - x0 < 1e-4f || z1 - z0 < 1e-4f) return;
            var first = vertices.Count;
            vertices.Add(new Vector3(x0, 0f, z0));
            vertices.Add(new Vector3(x0, 0f, z1));
            vertices.Add(new Vector3(x1, 0f, z1));
            vertices.Add(new Vector3(x1, 0f, z0));
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (sidewalkMaterial != null) Destroy(sidewalkMaterial);
            if (grassMaterial != null) Destroy(grassMaterial);
        }
    }
}
