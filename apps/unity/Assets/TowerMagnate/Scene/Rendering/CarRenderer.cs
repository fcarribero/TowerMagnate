using System;
using System.Runtime.InteropServices;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// Draws the elevator cars of the taken frame with Car.shader: one instanced draw of car boxes
    /// and one of door leaf quads (two per car), over a structured buffer of CarRecord. Apply uploads
    /// the cars when a frame carries a new people fill (cars are filled with the people). Advance runs
    /// every rendered frame: it eases each car's door openness toward its doors with StepOpenness,
    /// keeps it in a preallocated array by car key, and uploads the leaf widths. The draws are issued
    /// when the tower camera starts rendering, like the people's.
    /// </summary>
    public sealed class CarRenderer : MonoBehaviour
    {
        const string ShaderName = "TowerMagnate/Car";
        const string TransportAtlas = "transport";
        const int FirstCapacity = 64;
        /// <summary>Milliseconds the doors take to go from closed to open or back (DOOR_MS in elevatorLayer.ts).</summary>
        public const float DoorSeconds = 0.45f;

        /// <summary>DOOR_COLOR in elevatorLayer.ts.</summary>
        static readonly Color LeafColor = new Color32(0xa9, 0xa8, 0xb0, 0xff);

        static readonly int CarsId = Shader.PropertyToID("_Cars");
        static readonly int LeafWidthsId = Shader.PropertyToID("_LeafWidths");
        static readonly int PartId = Shader.PropertyToID("_Part");
        static readonly int CarSpritesId = Shader.PropertyToID("_CarSprites");
        static readonly int[] EdgeIds =
        {
            Shader.PropertyToID("_CarEdgeStandard"), Shader.PropertyToID("_CarEdgeService"), Shader.PropertyToID("_CarEdgeExpress"),
        };
        static readonly int LeafColorId = Shader.PropertyToID("_LeafColor");
        static readonly int UvRectsId = Shader.PropertyToID("_UvRects");
        static readonly int AtlasId = Shader.PropertyToID("_Atlas");
        static readonly int AtlasTexelId = Shader.PropertyToID("_AtlasTexel");

        static readonly int CarStride = Marshal.SizeOf<CarRecord>();

        /// <summary>Every car is drawn wherever it is, so the bounds hold the whole site and more.</summary>
        static readonly Bounds WorldBounds = new Bounds(new Vector3(WorldMap.Columns / 2f, 180f, 0f), new Vector3(1000f, 1000f, 20f));

        MaterialPropertyBlock boxes = null!;
        MaterialPropertyBlock leaves = null!;
        GraphicsBuffer? cars;
        GraphicsBuffer? leafWidths;
        Camera? towerCamera;
        Material? material;
        Mesh? cube;
        Mesh? quad;
        long uploadedFill = -1;
        int uploadedEpoch = -1;

        /// <summary>The cars on the GPU, in increasing key, and the drawn openness of each, 0 closed to 1 open.</summary>
        CarRecord[] records = new CarRecord[FirstCapacity];
        float[] openness = new float[FirstCapacity];
        /// <summary>The openness kept for the cars of the frame before, while they are matched by key.</summary>
        uint[] lastKeys = new uint[FirstCapacity];
        float[] lastOpenness = new float[FirstCapacity];
        float[] widths = new float[FirstCapacity];

        /// <summary>Test hook: the cars on the GPU, from the last frame applied.</summary>
        public int UploadedCars { get; private set; }

        /// <summary>Test hook: the car and leaf draws issued the last time the tower camera rendered (0 or 2).</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>Test hook: how open car `index` of the last frame applied is drawn.</summary>
        public float OpennessOf(int index) => openness[index];

        /// <summary>Gives the renderer the transport atlas and the one camera it draws for. Call once, right after AddComponent.</summary>
        public void Init(AtlasLibrary atlases, Camera camera)
        {
            towerCamera = camera;
            boxes = new MaterialPropertyBlock();
            leaves = new MaterialPropertyBlock();
            var shader = Shader.Find(ShaderName) ?? throw new InvalidOperationException("Shader " + ShaderName + " is missing");
            material = new Material(shader) { name = ShaderName, enableInstancing = false };
            cube = Meshes.UnitCube();
            quad = Meshes.UnitQuad();

            var catalog = atlases.Catalog;
            var atlas = -1;
            for (var index = 0; index < catalog.AtlasCount; index++)
            {
                if (catalog.AtlasName(index) == TransportAtlas) atlas = index;
            }
            if (atlas < 0) throw new InvalidOperationException("The " + TransportAtlas + " atlas is missing");
            var texture = atlases.Texture(atlas);
            var sprites = new Vector4();
            for (byte type = 0; type < 3; type++)
            {
                var sprite = catalog.Find(ElevatorPlan.CarSprite(type));
                if (sprite.IsNone || sprite.Atlas != atlas) throw new InvalidOperationException("The sprite " + ElevatorPlan.CarSprite(type) + " is missing");
                sprites[type] = sprite.Index;
                var edge = catalog.EdgeColor(sprite);
                var color = new Color32((byte)(edge & 0xff), (byte)((edge >> 8) & 0xff), (byte)((edge >> 16) & 0xff), 0xff);
                SetBoth(block => block.SetVector(EdgeIds[type], ((Color)color).linear));
            }
            SetBoth(block =>
            {
                block.SetBuffer(UvRectsId, atlases.UvRects(atlas));
                block.SetTexture(AtlasId, texture);
                block.SetVector(AtlasTexelId, new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
                block.SetVector(CarSpritesId, sprites);
                block.SetVector(LeafColorId, LeafColor.linear);
            });
            boxes.SetFloat(PartId, 0f);
            leaves.SetFloat(PartId, 1f);
            EnsureBuffers(FirstCapacity);
        }

        void SetBoth(Action<MaterialPropertyBlock> set)
        {
            set(boxes);
            set(leaves);
        }

        /// <summary>
        /// Takes the frame's cars when they are a new fill. Each car keeps the openness it had under
        /// the same key; a car new to the drawing, or every car of a new tower, starts at the doors it
        /// has at its "to" position. Main thread, once per taken frame.
        /// </summary>
        public void Apply(RenderFrame frame)
        {
            if (cars == null) return;
            var count = frame.CarCount;
            if (frame.PeopleFill == uploadedFill && frame.TowerEpoch == uploadedEpoch && count == UploadedCars) return;
            var sameTower = frame.TowerEpoch == uploadedEpoch;
            uploadedFill = frame.PeopleFill;
            uploadedEpoch = frame.TowerEpoch;

            // The openness of the cars drawn so far, by key, before the arrays take the new cars.
            var lastCount = sameTower ? UploadedCars : 0;
            Grow(ref lastKeys, lastCount);
            Grow(ref lastOpenness, lastCount);
            for (var index = 0; index < lastCount; index++)
            {
                lastKeys[index] = records[index].carKey;
                lastOpenness[index] = openness[index];
            }

            Grow(ref records, count);
            Grow(ref openness, count);
            Grow(ref widths, count);
            Array.Copy(frame.Cars, records, count);
            var j = 0;
            for (var index = 0; index < count; index++)
            {
                var key = records[index].carKey;
                while (j < lastCount && lastKeys[j] < key) j++;
                openness[index] = j < lastCount && lastKeys[j] == key
                    ? lastOpenness[j]
                    : (records[index].doorBits & CarRecord.OpenAtTo) != 0 ? 1f : 0f;
            }

            EnsureBuffers(count);
            if (count > 0) cars.SetData(records, 0, 0, count);
            UploadedCars = count;
        }

        /// <summary>
        /// Eases every car's doors toward where they should be at lerp factor t, by dt real seconds, and
        /// uploads the leaf widths. A car moving between two floors keeps its doors closed until it
        /// arrives, and one leaving a stop shuts them within CarRecord.DepartHold of the frame; a car standing still takes the doors of its "from" position for the first half
        /// of the frame and those of its "to" position after. Main thread, once per rendered frame.
        /// </summary>
        public void Advance(float t, float dt)
        {
            var count = UploadedCars;
            if (count == 0 || leafWidths == null) return;
            var amount = dt / DoorSeconds;
            for (var index = 0; index < count; index++)
            {
                ref readonly var car = ref records[index];
                var open = DoorsOpenAt(car, t);
                openness[index] = (float)ElevatorPlan.StepOpenness(openness[index], open, amount);
                // A departing car waits for its doors: they are shut by the time it moves.
                if (CarRecord.Departs(car)) openness[index] = Math.Min(openness[index], Math.Max(0f, 1f - t / CarRecord.DepartHold));
                widths[index] = ElevatorPlan.DoorLeafWidth((byte)car.shaftType, openness[index]);
            }
            leafWidths.SetData(widths, 0, 0, count);
        }

        /// <summary>Whether a car's doors should be open at lerp factor t, as Advance says.</summary>
        public static bool DoorsOpenAt(in CarRecord car, float t)
        {
            var atTo = (car.doorBits & CarRecord.OpenAtTo) != 0;
            if (car.fromY != car.toY) return t >= 1f && atTo;
            return t < 0.5f ? (car.doorBits & CarRecord.OpenAtFrom) != 0 : atTo;
        }

        static void Grow<T>(ref T[] array, int count)
        {
            if (array.Length >= count) return;
            var size = Math.Max(array.Length, FirstCapacity);
            while (size < count) size *= 2;
            var grown = new T[size];
            Array.Copy(array, grown, array.Length);
            array = grown;
        }

        void EnsureBuffers(int count)
        {
            if (cars != null && cars.count >= count) return;
            var capacity = Math.Max(cars?.count ?? FirstCapacity, FirstCapacity);
            while (capacity < count) capacity *= 2;
            cars?.Dispose();
            leafWidths?.Dispose();
            cars = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacity, CarStride);
            leafWidths = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacity, sizeof(float));
            SetBoth(block =>
            {
                block.SetBuffer(CarsId, cars);
                block.SetBuffer(LeafWidthsId, leafWidths);
            });
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera camera)
        {
            // Only the tower camera, as ChunkRenderer does.
            if (camera != towerCamera) return;
            LastDrawCalls = 0;
            if (material == null || cube == null || quad == null || UploadedCars == 0) return;
            var parameters = new RenderParams(material)
            {
                worldBounds = WorldBounds,
                matProps = boxes,
                camera = camera,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshPrimitives(in parameters, cube, 0, UploadedCars);
            parameters.matProps = leaves;
            Graphics.RenderMeshPrimitives(in parameters, quad, 0, UploadedCars * 2);
            LastDrawCalls = 2;
        }

        void OnDestroy()
        {
            cars?.Dispose();
            leafWidths?.Dispose();
            cars = null;
            leafWidths = null;
            if (material != null) Destroy(material);
            if (cube != null) Destroy(cube);
            if (quad != null) Destroy(quad);
        }
    }
}
