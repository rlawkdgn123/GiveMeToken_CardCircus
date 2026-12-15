using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Game.Presentation.Art
{
    // 슬롯마다 같은 형상을 공유한다. 키는 모델 종류별 고정 문자열이며 크기와 색은 캐시에 넣지 않는다.
    [NoAutoStaticsCleanup]
    internal sealed class ModelMesh
    {
        private static readonly Dictionary<string, Mesh> Shapes = new Dictionary<string, Mesh>();
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<int> indices = new List<int>();
        private readonly List<Vector2> uv = new List<Vector2>();

        public static GameObject Part(Transform parent, string key, Material material, Action<ModelMesh> build)
        {
            if (!Shapes.TryGetValue(key, out var mesh) || mesh == null)
            {
                var data = new ModelMesh();
                build(data);
                mesh = new Mesh { name = key };
                mesh.SetVertices(data.points);
                mesh.SetUVs(0, data.uv);
                mesh.SetTriangles(data.indices, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                Shapes[key] = mesh;
            }

            var part = PrimitiveFactory.Empty(parent, key);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            foreach (var v in new[] { a, b, c })
            {
                indices.Add(points.Count);
                points.Add(v);
                uv.Add(new Vector2(v.x + 0.5f, v.y + 0.5f));
            }
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        // Y축 회전 단면. 바닥 중심에서 바깥을 따라 윗면 중심으로 (반지름, 높이)를 나열한다.
        public void Turn(int sides, params (float radius, float y)[] profile)
        {
            Vector3 Point(int i, int j)
            {
                var angle = i * Mathf.PI * 2f / sides;
                var p = profile[j];
                return new Vector3(Mathf.Cos(angle) * p.radius, p.y, Mathf.Sin(angle) * p.radius);
            }
            for (var i = 0; i < sides; i++)
            for (var j = 1; j < profile.Length; j++)
            {
                var a = Point(i, j - 1);
                var b = Point(i, j);
                var c = Point(i + 1, j);
                var d = Point(i + 1, j - 1);
                if (profile[j].radius > 0f) Triangle(a, b, c);
                if (profile[j - 1].radius > 0f) Triangle(a, c, d);
            }
        }

        // XY 둥근 직사각형. z=0 앞면에서 +Z로 압출하며 깊이가 0이면 앞면만 만든다.
        public void Panel(float radius, float depth)
        {
            const int steps = 4;
            Vector3 Point(int i)
            {
                var corner = i / steps;
                var angle = (corner + (i % steps) / (steps - 1f)) * Mathf.PI * 0.5f;
                var half = 0.5f - radius;
                return new Vector3((corner == 0 || corner == 3 ? half : -half) + radius * Mathf.Cos(angle),
                    (corner < 2 ? half : -half) + radius * Mathf.Sin(angle), 0f);
            }

            var back = Vector3.forward * depth;
            for (var i = 0; i < 4 * steps; i++)
            {
                var a = Point(i);
                var b = Point((i + 1) % (4 * steps));
                Triangle(Vector3.zero, b, a);
                if (depth <= 0f) continue;
                Quad(a, b, b + back, a + back);
                Triangle(back, a + back, b + back);
            }
        }
    }
}
