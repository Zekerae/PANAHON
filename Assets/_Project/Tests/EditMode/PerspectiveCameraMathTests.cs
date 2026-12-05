using NUnit.Framework;
using UnityEngine;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Camera;
using Panahon.V2.Gameplay.World;

namespace Panahon.V2.Tests.EditMode
{
    public class PerspectiveCameraMathTests
    {
        [Test]
        public void RotateView_WrapsCleanlyAcrossAllFour90DegreeSteps()
        {
            Assert.AreEqual(CardinalView.East, PerspectiveCameraMath.RotateView(CardinalView.North, 1));
            Assert.AreEqual(CardinalView.South, PerspectiveCameraMath.RotateView(CardinalView.East, 1));
            Assert.AreEqual(CardinalView.West, PerspectiveCameraMath.RotateView(CardinalView.South, 1));
            Assert.AreEqual(CardinalView.North, PerspectiveCameraMath.RotateView(CardinalView.West, 1));
            Assert.AreEqual(CardinalView.West, PerspectiveCameraMath.RotateView(CardinalView.North, -1));
        }

        [Test]
        public void ProjectInputToWorld_RemainsOrthonormalAcrossCardinalViews()
        {
            CardinalView[] views = { CardinalView.North, CardinalView.East, CardinalView.South, CardinalView.West };
            foreach (var v in views)
            {
                PerspectiveCameraMath.GetBasis(v, out Vector3 right, out Vector3 forward);
                Assert.AreEqual(1f, right.magnitude, 0.001f);
                Assert.AreEqual(1f, forward.magnitude, 0.001f);
                Assert.AreEqual(0f, Vector3.Dot(right, forward), 0.001f);

                Vector3 projectedRight = PerspectiveCameraMath.ProjectInputToWorld(v, Vector2.right);
                Assert.AreEqual(right, projectedRight);
            }
        }

        [Test]
        public void SpatialMovementValidator_ClampsOutOfRangeTileAndSnapsOntoWalkableSurface()
        {
            var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry");
            var spanish = reg.GetEra(EraId.Spanish);
            var op = new OperativeMatchState { PlayerId = 0, CurrentEra = EraId.Spanish, TileIndex = 999 };

            Assert.IsTrue(SpatialMovementValidator.ValidateAndSnapOperative(spanish, op, 0, out Vector3 snapped));
            Assert.AreEqual(24, op.TileIndex);
            Assert.IsTrue(SpatialMovementValidator.IsWithinEraBounds(snapped));

            // Node 24 in Spanish is Artifact (elevation 2) -> higher Y than elevation 0
            var opFlat = new OperativeMatchState { PlayerId = 1, CurrentEra = EraId.Spanish, TileIndex = 0 };
            SpatialMovementValidator.ValidateAndSnapOperative(spanish, opFlat, 1, out Vector3 snappedFlat);
            Assert.Greater(snapped.y, snappedFlat.y);
        }
    }
}
