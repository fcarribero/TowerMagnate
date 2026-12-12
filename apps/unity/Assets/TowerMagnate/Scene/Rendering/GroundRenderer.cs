using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The ground: a grass plane level with the top of the lobby slab (StructureGeometry.SlabThickness)
    /// from the unit fronts (StructureGeometry.FrontZ, z = 0) to the back of the building (StructureGeometry.BackZ, z = 3),
    /// with a hole over each run of level -1 or level 1 in the tower's depth, so the basement
    /// shows as a cut-away from above. One mesh, rebuilt only when the row of level -1 changes. Unlit, with
    /// the light of the sky phase given by SceneLighting as a color multiplier.
    /// </summary>
    public sealed class GroundRenderer : MonoBehaviour
    {
        /// <summary>The ground's height: the top of the lobby slab, so the lobby floor is level with the grass.</summary>
        public static readonly float Y = WorldMap.FloorY(1) + StructureGeometry.SlabThickness;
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
        string? lobbyRow;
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
            ground.Rebuild(null, null);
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
            var lobby = layout?.Rows[WorldMap.LevelIndex(1)]?.Cells;
            // By value: every layout version builds new row strings, and most builds leave these rows alone.
            if (built && string.Equals(row, basementRow, StringComparison.Ordinal) && string.Equals(lobby, lobbyRow, StringComparison.Ordinal)) return;
            Rebuild(row, lobby);
        }

        /// <summary>Whether a column is built in either row: the ground has a hole there.</summary>
        static bool Built(string? basement, string? lobby, int column) =>
            (basement != null && column < basement.Length && basement[column] != '.') || (lobby != null && column < lobby.Length && lobby[column] != '.');

        void Rebuild(string? row, string? lobby = null)
        {
            basementRow = row;
            lobbyRow = lobby;
            built = true;
            BuildCount++;
            holes.Clear();
            // A hole over each basement run, which shows as a cut-away from above, and under each run of
            // level 1, whose slab top is level with the ground and would fight it for depth.
            var length = Math.Max(row?.Length ?? 0, lobby?.Length ?? 0);
            var column = 0;
            while (column < length)
            {
                if (!Built(row, lobby, column))
                {
                    column++;
                    continue;
                }
                var end = column;
                while (end + 1 < length && Built(row, lobby, end + 1)) end++;
                holes.Add((column - EdgeWidth, end + 1 + EdgeWidth));
                column = end + 1;
            }

            vertices.Clear();
            sidewalk.Clear();
            grass.Clear();
            var x = MinX;
            foreach (var (from, to) in holes)
            {
                Rectangle(x, from, StructureGeometry.FrontZ, StructureGeometry.BackZ, grass);
                x = to;
            }
            Rectangle(x, MaxX, StructureGeometry.FrontZ, StructureGeometry.BackZ, grass);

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
            vertices.Add(new Vector3(x0, Y, z0));
            vertices.Add(new Vector3(x0, Y, z1));
            vertices.Add(new Vector3(x1, Y, z1));
            vertices.Add(new Vector3(x1, Y, z0));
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
