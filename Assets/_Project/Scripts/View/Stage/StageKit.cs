using UnityEngine;
using UnityEngine.Rendering;

namespace Silence.View
{
    /// <summary>
    /// What the ship stage needs that only the editor can find: built by Silence > Build Stage into
    /// Resources/Stage/StageKit, with one prefab per model beside it (see <see cref="PixelStage"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "Silence/Stage Kit")]
    public sealed class StageKit : ScriptableObject
    {
        public const string ResourcePath = "Stage/StageKit";

        /// <summary>The renderer the stage's camera draws with (outlines, palette, glow), as its place in the pipeline's list.</summary>
        public int RendererIndex = 1;
        public VolumeProfile Glow;
        /// <summary>Shows the stage's picture on the battle screen; pure black is see-through.</summary>
        public Material Picture;
        /// <summary>The pale see-through copy that shows where a ship ends its turn.</summary>
        public Material Ghost;
        /// <summary>The table under the ships: grid, range rings and edge, drawn by the stage so they share its pixels.</summary>
        public Material Table;

        static StageKit loaded;
        static bool tried;

        public static StageKit Load()
        {
            if (!tried) { loaded = Resources.Load<StageKit>(ResourcePath); tried = true; }
            return loaded;
        }
    }
}
