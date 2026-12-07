using UnityEngine;

// Mariam's footstep sounds (Assets/Audio/Edited/Footstep_*) for every level.
// Clips are set in Assets/IslandUI/Resources/CharacterSkinSettings.asset.
// Grass on terrain, stone on everything else.
public static class IslandFootsteps
{
    static CharacterSkinSettings settings;
    static bool loaded;

    static CharacterSkinSettings Settings
    {
        get
        {
            if (!loaded) { settings = Resources.Load<CharacterSkinSettings>("CharacterSkinSettings"); loaded = true; }
            return settings;
        }
    }

    /// Plays one step at the player's feet. Returns false if no clips are set (caller can use its own sound).
    public static bool Play(Vector3 feet, float volumeScale = 1f)
    {
        var s = Settings;
        if (s == null) return false;
        bool grass = OnTerrain(feet);
        var clips = grass ? s.grassSteps : s.stoneSteps;
        if (clips == null || clips.Length == 0) clips = grass ? s.stoneSteps : s.grassSteps;
        if (clips == null || clips.Length == 0) return false;
        AudioFX.Play(clips, s.stepVolume * volumeScale);
        return true;
    }

    static bool OnTerrain(Vector3 feet)
    {
        if (Physics.Raycast(feet + Vector3.up * 0.6f, Vector3.down, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
            return hit.collider is TerrainCollider;
        return true;
    }
}
