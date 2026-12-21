using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Characters;
using UnityEngine;

namespace ResortIsland.Tests
{
    public class GuestQueueLayoutTests
    {
        [Test]
        public void SpotsFollowTheApproachPathOutwardAndRemainDistinct()
        {
            var approach = new[]
            {
                new Vector3Int(0, 0, 0),
                new Vector3Int(1, 0, 0),
                new Vector3Int(2, 0, 0)
            };
            var layout = new GuestQueueLayout(approach, _ => true, Vector3Int.down);
            var spots = new List<Vector3Int>();

            for (int spot = 0; spot < 6; spot++)
            {
                Assert.IsTrue(layout.TryGetCell(spot, out Vector3Int cell));
                spots.Add(cell);
            }

            CollectionAssert.AreEqual(new[]
            {
                new Vector3Int(2, 0, 0),
                new Vector3Int(1, 0, 0),
                new Vector3Int(0, 0, 0),
                new Vector3Int(-1, 0, 0),
                new Vector3Int(-2, 0, 0),
                new Vector3Int(-3, 0, 0)
            }, spots);
            Assert.AreEqual(spots.Count, new HashSet<Vector3Int>(spots).Count);
        }

        [Test]
        public void SpotExtensionFindsAnotherWalkableDirectionWhenTheLineIsBlocked()
        {
            var layout = new GuestQueueLayout(
                new[] { Vector3Int.zero },
                cell => cell == Vector3Int.up || cell == new Vector3Int(0, 2, 0),
                Vector3Int.left);

            Assert.IsTrue(layout.TryGetCell(0, out Vector3Int first));
            Assert.IsTrue(layout.TryGetCell(1, out Vector3Int second));
            Assert.IsTrue(layout.TryGetCell(2, out Vector3Int third));

            Assert.AreEqual(Vector3Int.zero, first);
            Assert.AreEqual(Vector3Int.up, second);
            Assert.AreEqual(new Vector3Int(0, 2, 0), third);
        }

        [Test]
        public void CellsListsTheFirstSpotsFromTheEntranceOutward()
        {
            var approach = new[] { new Vector3Int(0, 0, 0), new Vector3Int(1, 0, 0), new Vector3Int(2, 0, 0) };
            var layout = new GuestQueueLayout(approach, _ => true, Vector3Int.down);

            CollectionAssert.AreEqual(new[] { new Vector3Int(2, 0, 0), new Vector3Int(1, 0, 0) }, layout.Cells(2));
            CollectionAssert.IsEmpty(layout.Cells(0));
        }

        [Test]
        public void SpotsBeyondTheStandableCellsCrowdOntoTheQueueTail()
        {
            var approach = new[]
            {
                new Vector3Int(0, 0, 0),
                new Vector3Int(1, 0, 0),
                new Vector3Int(2, 0, 0),
                new Vector3Int(3, 0, 0)
            };
            var layout = new GuestQueueLayout(approach, cell => System.Array.IndexOf(approach, cell) >= 0, Vector3Int.down);
            var spots = new List<Vector3Int>();

            for (int spot = 0; spot < 8; spot++)
            {
                Assert.IsTrue(layout.TryGetCell(spot, out Vector3Int cell));
                spots.Add(cell);
            }

            CollectionAssert.AreEqual(new[]
            {
                new Vector3Int(3, 0, 0),
                new Vector3Int(2, 0, 0),
                new Vector3Int(1, 0, 0),
                new Vector3Int(0, 0, 0),
                new Vector3Int(0, 0, 0),
                new Vector3Int(1, 0, 0),
                new Vector3Int(2, 0, 0),
                new Vector3Int(0, 0, 0)
            }, spots);
            Assert.IsTrue(spots.TrueForAll(cell => System.Array.IndexOf(approach, cell) >= 0));
        }
    }
}
