using DefendOrAttack.Controls;
using UnityEngine;

namespace DefendOrAttack.Core
{
    /// <summary>
    /// Owns the single <see cref="GameControls"/> instance for this process.
    /// The Interface map (Esc, M, B, F1, F10) is always enabled; gameplay maps are toggled by their systems.
    /// </summary>
    public static class GameInput
    {
        static GameControls controls;

        public static GameControls Controls
        {
            get
            {
                if (controls == null)
                {
                    controls = new GameControls();
                    controls.Interface.Enable();
                }
                return controls;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            controls?.Dispose();
            controls = null;
        }
    }
}
