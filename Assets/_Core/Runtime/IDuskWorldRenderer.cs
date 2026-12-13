using UnityEngine;

namespace DuskCore.Runtime
{
    /// <summary>Abstraction over the world renderer so Infrastructure can call it without referencing Features.</summary>
    public interface IDuskWorldRenderer
    {
        void CompleteStreaming();
        void PrepareMaterials(uint seed);
        void FinalizeWorld(Transform player);
        void RebuildVisibleChunks(bool force = false);
        bool IsPlayableAreaReady { get; }
        int PlayableChunkCount { get; }
        void Initialize(uint seed, Transform player);
    }
}