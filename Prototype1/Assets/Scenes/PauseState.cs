// Simple global flag used by gameplay scripts to know the game is paused (UI open).
public static class PauseState
{
    // true when in-game menu or other exclusive UI is open and gameplay should ignore input
    public static bool IsPaused = false;
}