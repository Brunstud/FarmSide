using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public sealed class FarmAnimalCare : XRSimpleInteractable
{
    [SerializeField] FarmCare farm;
    [SerializeField] bool milking;
    [SerializeField] Material heartMaterial;
    int lastCareDay;
    internal string FeedingSignal => milking ? "fed:cow" : "fed:sheep";
    internal FarmActionAudio.Cue CallSound => milking ? FarmActionAudio.Cue.Moo : FarmActionAudio.Cue.Baa;

    protected override void OnHoverEntered(HoverEnterEventArgs args)
    {
        base.OnHoverEntered(args);
        if (lastCareDay != farm.Day)
            farm.FirstUse(milking ? "Select the cow to milk her." : "Select a sheep to shear its wool.", transform.position);
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        var bounds = colliders[0].bounds;
        var above = new Vector3(bounds.center.x, bounds.max.y + .12f, bounds.center.z);
        if (lastCareDay == farm.Day)
        {
            farm.ShowRecovery(milking ? "Already milked. Come back tomorrow." : "Already sheared. Come back tomorrow.", above);
            return;
        }
        lastCareDay = farm.Day;
        farm.RecordAnimalCare(milking, above);
        FarmActionAudio.Play(milking ? FarmActionAudio.Cue.Moo : FarmActionAudio.Cue.Baa, this, bounds.center);
        EmitHearts(above);
        GameEvents.Raise(milking ? "milked:cow" : "sheared:sheep");
    }

    void EmitHearts(Vector3 position)
    {
        var emitter = new GameObject("Animal care hearts");
        emitter.transform.SetParent(transform, true);
        emitter.transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.up, Vector3.forward));
        var particles = emitter.AddComponent<ParticleSystem>();
        particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = .1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.7f, 1.15f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, .7f);
        main.startSize = new ParticleSystem.MinMaxCurve(.09f, .16f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 24;
        shape.radius = .18f;
        var emission = particles.emission;
        emission.rateOverTime = 0;
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = heartMaterial;
        particles.Play();
        particles.Emit(8);
    }
}
