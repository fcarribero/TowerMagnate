using System.Runtime.InteropServices;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Tests.PlayMode
{
    public sealed class PersonFramesShaderTests
    {
        const string ProbePath = "Assets/TowerMagnate/Shaders/InsideMotionProbe.compute";

        /// <summary>One probe input, matched by FrameInput in InsideMotionProbe.compute: 16 bytes.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct FrameInput
        {
            public uint id;
            public uint flags;
            public float column;
            public float animMs;
        }

        [Test]
        public void ShaderPicksTheReferenceFrame()
        {
#if UNITY_EDITOR
            var probe = UnityEditor.AssetDatabase.LoadAssetAtPath<ComputeShader>(ProbePath);
#else
            ComputeShader? probe = null;
#endif
            Assert.IsNotNull(probe, ProbePath);
            var ids = new uint[] { 0, 7, 12, 99, 1009, 54321, 4_000_000_000 };
            var times = new float[] { 0f, 125f, 499f, 500f, 1250f, 777_777f, 4_194_000f };
            var inputs = new System.Collections.Generic.List<FrameInput>();
            // Columns in sixteenths, a little off each so a float and a double floor the same.
            for (var sixteenths = 0; sixteenths < 16 * 300; sixteenths += 3)
            {
                for (var flags = 0u; flags < 3u; flags++)
                {
                    inputs.Add(new FrameInput
                    {
                        id = ids[sixteenths % ids.Length],
                        flags = flags,
                        column = sixteenths / 16f + 1f / 64f,
                        animMs = times[(sixteenths / 3) % times.Length] + 1f / 64f,
                    });
                }
            }
            var count = inputs.Count;
            var results = new uint[count];
            using (var input = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, Marshal.SizeOf<FrameInput>()))
            using (var output = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, 4))
            {
                input.SetData(inputs);
                var kernel = probe!.FindKernel("FrameProbe");
                probe.SetBuffer(kernel, "_FrameInputs", input);
                probe.SetBuffer(kernel, "_Frames", output);
                probe.SetInt("_Count", count);
                probe.Dispatch(kernel, (count + 63) / 64, 1, 1);
                output.GetData(results);
            }

            for (var index = 0; index < count; index++)
            {
                var sample = inputs[index];
                var walking = (sample.flags & 1u) != 0;
                var idle = (sample.flags & 2u) != 0;
                var expected = PersonFrames.Frame(walking, idle, sample.column, sample.animMs, sample.id);
                Assert.AreEqual((uint)expected, results[index], "p" + sample.id + " walking " + walking + " idle " + idle + " column " + sample.column + " at " + sample.animMs + " ms");
            }
        }
    }
}
