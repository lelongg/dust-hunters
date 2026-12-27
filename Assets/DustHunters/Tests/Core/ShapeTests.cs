using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.ContaminationSystem;
using DustHunters.Core.CreatureSystem;
using DustHunters.Core.Shapes;
using NUnit.Framework;

namespace DustHunters.Core.Tests
{
    public class ShapeTests
    {
        static IEnumerable<TestCaseData> Shapes()
        {
            foreach (var species in Bestiary.All)
                foreach (var detailed in new[] { true, false })
                    yield return new TestCaseData(CreatureShapes.Create(species.Id, 0, detailed), detailed ? 16000 : 4000)
                        .SetName($"{species.Id} {(detailed ? "de près" : "de loin")}");
            foreach (var spec in ContaminationCatalog.All)
                yield return new TestCaseData(ContaminationShapes.Create(spec.Kind), 3500).SetName(spec.Kind.ToString());
        }

        [TestCaseSource(nameof(Shapes))]
        public void MeshIsValidAndWithinBudget(Shape shape, int maxTriangles)
        {
            Assert.That(shape.Triangles.Count / 3, Is.LessThan(maxTriangles));
            Assert.That(shape.Positions.Count, Is.LessThan(65535));
            var consistent = 0;
            var opposed = 0;
            for (var i = 0; i < shape.Triangles.Count; i += 3)
            {
                var a = shape.Positions[shape.Triangles[i]];
                var normal = Vector3.Cross(shape.Positions[shape.Triangles[i + 1]] - a, shape.Positions[shape.Triangles[i + 2]] - a);
                if (normal.Length() < 1e-9f) continue;
                if (Vector3.Dot(normal, shape.Normals[shape.Triangles[i]]) > 0f) consistent++;
                else opposed++;
                Assert.That(float.IsNaN(a.X + a.Y + a.Z), Is.False);
            }
            Assert.That(consistent, Is.GreaterThanOrEqualTo(opposed));
        }
    }
}
