using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ResortIsland.Characters;
using ResortIsland.Resort;
using UnityEngine;

namespace ResortIsland.Tests
{
    public class WorkerAssignmentTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject gameObject in objects)
                if (gameObject != null) Object.DestroyImmediate(gameObject);
            objects.Clear();
        }

        [Test]
        public void RequiredWorkerCount_IsTheWorkersOfTheConfigs()
        {
            Assert.AreEqual(2, WorkerAssignment.RequiredWorkerCount(3, 2));
            Assert.AreEqual(2, WorkerAssignment.RequiredWorkerCount(5, 2));
            Assert.AreEqual(3, WorkerAssignment.RequiredWorkerCount(4, 3));
        }

        [Test]
        public void RequiredWorkerCount_IsNeverMoreThanBuildings()
        {
            Assert.AreEqual(0, WorkerAssignment.RequiredWorkerCount(0, 2));
            Assert.AreEqual(1, WorkerAssignment.RequiredWorkerCount(1, 2));
            Assert.AreEqual(0, WorkerAssignment.RequiredWorkerCount(3, -1));
        }

        [Test]
        public void RequiredWorkerCount_RejectsNegativeBuildingCount()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => WorkerAssignment.RequiredWorkerCount(-1, 2));
        }

        [Test]
        public void Assign_IsIdempotentAndRejectsDuplicateBuildingOccupancy()
        {
            PlacedBuilding building = CreateBuilding();
            WorkerAI first = CreateWorker();
            WorkerAI second = CreateWorker();
            WorkerBuildingOccupancy occupancy = building.gameObject.AddComponent<WorkerBuildingOccupancy>();

            Assert.IsTrue(first.Assign(building, Vector3Int.one));
            Assert.IsTrue(first.Assign(building, Vector3Int.one));
            Assert.IsFalse(second.Assign(building, Vector3Int.one));

            Assert.AreEqual(1, occupancy.Occupancy);
            Assert.AreSame(building, first.AssignedBuilding);
            Assert.IsNull(second.AssignedBuilding);
            Assert.IsTrue(first.Assign(null, Vector3Int.zero));
            Assert.AreEqual(0, occupancy.Occupancy);
            Assert.IsNull(first.AssignedBuilding);
        }

        [Test]
        public void TutorialHighlights_AreTemporaryAndDoNotChangeWorkerSelection()
        {
            WorkerAI worker = CreateWorker();
            typeof(WorkerAI).GetMethod("EnsureSelectionOutline", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(worker, null);
            SpriteRenderer outline = worker.transform.Find("WorkerSelectionOutline").GetComponent<SpriteRenderer>();

            Assert.IsFalse(outline.enabled, "a tutorial target is not selected until tapped");
            worker.SetSelected(true);
            Assert.IsTrue(outline.enabled, "the worker ring appears after the player selects the worker");
            worker.SetSelected(false);
            Assert.IsFalse(outline.enabled);

            worker.SetTutorialHighlighted(true);
            Assert.IsTrue(outline.enabled);
            worker.SetTutorialHighlighted(false);
            Assert.IsFalse(outline.enabled);

            worker.SetSelected(true);
            worker.SetTutorialHighlighted(true);
            worker.SetTutorialHighlighted(false);
            Assert.IsTrue(outline.enabled, "the normal selected state survives tutorial cleanup");
            worker.SetSelected(false);
            Assert.IsFalse(outline.enabled);
        }

        [Test]
        public void BuildingTutorialHighlight_CanBeCleared()
        {
            PlacedBuilding building = CreateBuilding();
            building.gameObject.AddComponent<SpriteRenderer>();

            building.SetTutorialHighlighted(true);
            Transform highlight = building.transform.Find("BuildingTutorialHighlight");
            Assert.IsNotNull(highlight);
            Assert.IsTrue(highlight.GetComponent<SpriteRenderer>().enabled);

            building.SetTutorialHighlighted(false);
            Assert.IsFalse(highlight.GetComponent<SpriteRenderer>().enabled);
        }

        [Test]
        public void TutorialReservation_LeavesTheFirstWorkerIdle()
        {
            PlacedBuilding source = CreateBuilding();
            PlacedBuilding otherBuilding = CreateBuilding();
            PlacedBuilding target = CreateBuilding();
            WorkerAI first = CreateWorker();
            WorkerAI second = CreateWorker();
            Assert.IsTrue(first.Assign(source, Vector3Int.zero));
            Assert.IsTrue(second.Assign(otherBuilding, Vector3Int.one));
            ResortManager resort = CreateResortWithWorkerAndBuildings(first, source, otherBuilding, target);
            AddToFieldList(resort, "workers", second.gameObject);

            WorkerAI reserved = resort.ReserveFirstWorkerForTutorial();

            Assert.AreSame(first, reserved);
            Assert.IsNull(first.AssignedBuilding);
            Assert.IsFalse(resort.HasWorkerAtBuilding(source));
            Assert.IsTrue(resort.HasWorkerAtBuilding(otherBuilding));
            Assert.IsFalse(resort.HasWorkerAtBuilding(target));
            Assert.AreSame(first, resort.ReserveFirstWorkerForTutorial(), "repeated tutorial refreshes keep the same worker idle");
        }

        [Test]
        public void ReassignSelectedWorker_IsImmediateAndBreakRejectionDoesNotMutate()
        {
            PlacedBuilding source = CreateBuilding();
            PlacedBuilding target = CreateBuilding();
            WorkerAI worker = CreateWorker();
            Assert.IsTrue(worker.Assign(source, Vector3Int.zero));
            WorkerBuildingOccupancy sourceOccupancy = source.GetComponent<WorkerBuildingOccupancy>();
            WorkerBuildingOccupancy targetOccupancy = target.gameObject.AddComponent<WorkerBuildingOccupancy>();

            ResortManager resort = CreateResortWithWorkerAndBuildings(worker, source, target);
            resort.SelectWorker(worker);
            worker.BeginBreak();

            Assert.IsFalse(worker.Assign(target, Vector3Int.one));
            Assert.IsFalse(resort.ReassignSelectedWorker(target));
            Assert.AreSame(worker, resort.SelectedWorker);
            Assert.AreSame(source, worker.AssignedBuilding);
            Assert.AreEqual(1, sourceOccupancy.Occupancy);
            Assert.AreEqual(0, targetOccupancy.Occupancy);

            worker.EndBreak();
            Assert.IsTrue(resort.ReassignSelectedWorker(target));
            Assert.IsNull(resort.SelectedWorker);
            Assert.AreSame(target, worker.AssignedBuilding);
            Assert.AreEqual(0, sourceOccupancy.Occupancy);
            Assert.AreEqual(1, targetOccupancy.Occupancy);
        }

        [Test]
        public void MoveWorker_GoesOnlyToABuildingWithoutAWorker()
        {
            PlacedBuilding first = CreateBuilding();
            PlacedBuilding second = CreateBuilding();
            PlacedBuilding empty = CreateBuilding();
            WorkerAI mover = CreateWorker();
            WorkerAI other = CreateWorker();
            Assert.IsTrue(mover.Assign(first, Vector3Int.zero));
            Assert.IsTrue(other.Assign(second, Vector3Int.zero));
            ResortManager resort = CreateResortWithWorkerAndBuildings(mover, first, second, empty);
            AddToFieldList(resort, "workers", other.gameObject);
            // the slot search reads where the other worker stands, so the resort needs its grid
            typeof(ResortManager).GetField("grid", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(resort, resort.gameObject.AddComponent<Grid>());
            var moved = new List<string>();
            bool assignmentCommittedWhenEventRaised = false;
            resort.Moved += need =>
            {
                moved.Add(need);
                assignmentCommittedWhenEventRaised = mover.AssignedBuilding == empty &&
                                                    resort.WorkerAt(empty) == mover &&
                                                    resort.WorkerAt(first) == null;
            };

            Assert.IsFalse(resort.MoveWorker(mover, second), "the second building has a worker");
            Assert.IsFalse(resort.MoveWorker(mover, first), "already there");
            Assert.AreSame(first, mover.AssignedBuilding);

            Assert.IsTrue(resort.MoveWorker(mover, empty), "a dragged worker does not have to be selected");
            Assert.AreSame(empty, mover.AssignedBuilding);
            Assert.AreSame(mover, resort.WorkerAt(empty));
            Assert.IsNull(resort.WorkerAt(first));
            Assert.AreEqual(2, resort.WorkerCount);
            Assert.AreEqual(1, moved.Count);
            Assert.IsTrue(assignmentCommittedWhenEventRaised, "the assignment event is raised after state is committed");
        }

        private PlacedBuilding CreateBuilding()
        {
            GameObject gameObject = new GameObject("Building");
            objects.Add(gameObject);
            return gameObject.AddComponent<PlacedBuilding>();
        }

        private WorkerAI CreateWorker()
        {
            GameObject gameObject = new GameObject("Worker");
            objects.Add(gameObject);
            return gameObject.AddComponent<WorkerAI>();
        }

        private ResortManager CreateResortWithWorkerAndBuildings(WorkerAI worker,
            params PlacedBuilding[] buildings)
        {
            GameObject gameObject = new GameObject("Resort");
            objects.Add(gameObject);
            ResortManager resort = gameObject.AddComponent<ResortManager>();
            AddToFieldList(resort, "workers", worker.gameObject);
            foreach (PlacedBuilding building in buildings)
                AddToFieldList(resort, "buildings", building);
            return resort;
        }

        private static void AddToFieldList<T>(object instance, string name, T value)
        {
            FieldInfo field = typeof(ResortManager).GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field, "Expected test setup field " + name);
            ((List<T>)field.GetValue(instance)).Add(value);
        }
    }
}
