using System;
using System.Collections.Generic;
using UnityEngine;

public interface ISimulationFacade
{
    event Action<int> OnPresetLoaded;
    event Action<string> OnStatusMessage;

    bool IsPaused { get; }
    float TimeScale { get; }
    int CurrentPresetIndex { get; }
    IReadOnlyList<GameObject> SpawnedObjects { get; }

    void LoadPreset(int index);
    void SetPaused(bool paused);
    void TogglePause();
    void RestartSimulation();
    void SetTimeScale(float scale);
    void SetEmitterBeamMode(RadiationEmitter.BeamMode mode);
    void SetSelectedDeviceState(GameObject target, bool turnOn);
    void SpawnSandboxItem(string itemKey);
    void DeleteObject(GameObject target);
    void ClearAllSpawned();
    void RebuildDosimeterGrid(int countX, int countZ, float spacing, float scale);
    RadiationEmitter GetPrimaryEmitter();
}
