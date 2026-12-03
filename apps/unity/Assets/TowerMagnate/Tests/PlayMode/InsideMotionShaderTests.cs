using System;
using System.IO;
using System.Runtime.InteropServices;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TowerMagnate.Client.Tests.PlayMode
{
    public sealed class InsideMotionShaderTests
    {
        const string ProbePath = "Assets/TowerMagnate/Shaders/InsideMotionProbe.compute";
        const float ColumnTolerance = 0.0625f;

        /// <summary>One probe input, matched by ProbeInput in InsideMotionProbe.compute: 32 bytes.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct ProbeInput
        {
            public uint id;
            public uint from;
            public uint width;
            public float timeMs;
            public float personWidth;
            public uint pad0, pad1, pad2;
        }

        [Test]
        public void ShaderMatchesTheReferenceWithinASixteenthColumn()
        {
#if UNITY_EDITOR
            var probe = UnityEditor.AssetDatabase.LoadAssetAtPath<ComputeShader>(ProbePath);
#else
            ComputeShader? probe = null;
#endif
            Assert.IsNotNull(probe, ProbePath);
            var fixture = JObject.Parse(File.ReadAllText(Path.GetFullPath("../../packages/engine-cs/fixtures/client/inside-motion.json")));
            var times = fixture["times"]!.ToObject<float[]>()!;
            var looks = (JArray)fixture["looks"]!;
            var count = looks.Count * times.Length;
            var inputs = new ProbeInput[count];
            var expectedX = new float[count];
            var expectedFlags = new int[count];
            var at = 0;
            foreach (var entry in looks)
            {
                var xs = entry["x"]!.ToObject<double[]>()!;
                var flags = entry["flags"]!.ToObject<int[]>()!;
                for (var index = 0; index < times.Length; index++)
                {
                    Assert.Less(times[index], 4_194_304f);
                    inputs[at] = new ProbeInput
                    {
                        id = (uint)entry["id"]!,
                        from = (uint)entry["from"]!,
                        width = (uint)entry["width"]!,
                        timeMs = times[index],
                        personWidth = (float)entry["personWidth"]!,
                    };
                    expectedX[at] = (float)xs[index];
                    expectedFlags[at] = flags[index];
                    at++;
                }
            }

            var results = new Vector4[count];
            using (var input = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, Marshal.SizeOf<ProbeInput>()))
            using (var output = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, 16))
            {
                input.SetData(inputs);
                var kernel = probe!.FindKernel("Probe");
                probe.SetBuffer(kernel, "_Inputs", input);
                probe.SetBuffer(kernel, "_Results", output);
                probe.SetInt("_Count", count);
                probe.Dispatch(kernel, (count + 63) / 64, 1, 1);
                output.GetData(results);
            }

            var worstX = 0f;
            for (var index = 0; index < count; index++)
            {
                var input = inputs[index];
                var label = "p" + input.id + " in " + input.from + "+" + input.width + " width " + input.personWidth + " at " + input.timeMs + " ms";
                var result = results[index];
                worstX = Math.Max(worstX, Math.Abs(result.x - expectedX[index]));
                Assert.AreEqual(expectedX[index], result.x, ColumnTolerance, label + " x");
                Assert.AreEqual((expectedFlags[index] & 1) != 0, result.y > 0.5f, label + " facing");
                Assert.AreEqual((expectedFlags[index] & 2) != 0, result.z > 0.5f, label + " walking");
            }
            Debug.Log("InsideMotionShaderTests: " + count + " samples, worst x error " + worstX + " columns");
        }
    }
}
