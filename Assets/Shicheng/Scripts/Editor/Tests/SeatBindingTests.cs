using System.Linq;
using FarmSide.Story.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// S-A (P0: every sit / lie failed): NpcSeatController is serialized on the NPC in Shicheng_NPC, but NpcActor is added at run time
    /// (FarmNpcContent.Bind) after the scene's Awake. These EditMode tests (no frames, Awake is not called) build that order and an
    /// outfit swap and check that the seat controller still finds its body and the Animator / controller in use.
    /// </summary>
    public class SeatBindingTests
    {
        const string ControllerPath = "Assets/Shicheng/Animations/NPC_Locomotion.controller";
        GameObject root;

        [TearDown]
        public void Clean()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        GameObject Npc(out NPCMotor motor, out Animator model)
        {
            root = new GameObject("NPC");
            root.AddComponent<NavMeshAgent>();
            motor = root.AddComponent<NPCMotor>();
            var child = new GameObject("Model");
            child.transform.SetParent(root.transform, false);
            model = child.AddComponent<Animator>();
            model.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            motor.animator = model;
            return root;
        }

        [Test]
        public void SeatControllerAddedBeforeTheActorStillFindsIt()
        {
            Npc(out var motor, out _);
            var seats = root.AddComponent<NpcSeatController>();   // the scene component, first
            var actor = root.AddComponent<NpcActor>();            // FarmNpcContent.Bind, later
            Assert.AreSame(actor, seats.Actor, "the seat controller must resolve the run-time NpcActor");
            Assert.AreSame(motor, seats.Motor);
        }

        [Test]
        public void BindHandsTheBodyOver()
        {
            Npc(out var motor, out _);
            var seats = root.AddComponent<NpcSeatController>();
            var actor = root.AddComponent<NpcActor>();
            seats.Bind(actor, motor);
            Assert.AreSame(actor, seats.Actor);
        }

        [Test]
        public void AfterAnOutfitSwapTheAnimatorAndControllerAreTheNewOnes()
        {
            Npc(out var motor, out var oldModel);
            var seats = root.AddComponent<NpcSeatController>();
            root.AddComponent<NpcActor>();
            var next = new GameObject("Model_Kitchen");
            next.transform.SetParent(root.transform, false);
            var newModel = next.AddComponent<Animator>();

            NpcOutfit.CopyAnimatorSetup(oldModel, newModel);   // what NpcOutfit.Swap does
            motor.RebindAnimator(newModel);

            Assert.AreSame(newModel, seats.Animator, "seat code must read the Animator in use now");
            Assert.IsNotNull(newModel.runtimeAnimatorController, "the new model must get the locomotion controller");
            Assert.AreSame(oldModel.runtimeAnimatorController, newModel.runtimeAnimatorController);
            Assert.IsNotNull(seats.Actor, "the seat controller keeps its body across the swap");
        }

        [Test]
        public void LocomotionControllerStillHasThePoseStatesAndTriggers()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.IsNotNull(controller, ControllerPath);
            var states = controller.layers[0].stateMachine.states.Select(s => s.state.name).ToList();
            foreach (var name in new[] { "StandToSit", "SitToStand", "LieDown", "LieUp", "Sit", "Lie", "Idle" })
                Assert.Contains(name, states, $"state '{name}' (Add Poses To Locomotion Animator)");
            var triggers = controller.parameters.Where(p => p.type == AnimatorControllerParameterType.Trigger).Select(p => p.name).ToList();
            foreach (var name in new[] { "Sit", "Lie", "Stand" })
                Assert.Contains(name, triggers, $"trigger '{name}'");
            foreach (var s in controller.layers[0].stateMachine.states)
                if (states.Contains(s.state.name) && new[] { "StandToSit", "SitToStand", "LieDown", "LieUp", "Sit", "Lie" }.Contains(s.state.name))
                    Assert.IsNotNull(s.state.motion, $"state '{s.state.name}' has no clip");
        }
    }
}
