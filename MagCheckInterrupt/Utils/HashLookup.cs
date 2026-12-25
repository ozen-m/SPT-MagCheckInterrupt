using System.Collections.Generic;
using UnityEngine;

namespace MagCheckInterrupt.Utils;

public static class HashLookup
{
    public static readonly int ChamberCatchCheckHash = Animator.StringToHash("CHECK CHAMBER CATCHED");
    public static readonly int ChamberCatchReloadStartHash = Animator.StringToHash("RELOAD CATCH START");

    private static readonly HashSet<int> _magCheckHashes =
    [
        Animator.StringToHash("CHECK"),
        Animator.StringToHash("CHECK MAG"),
        Animator.StringToHash("MAG CHECK"), // WTT-Armory FN Evolys
        1180283072, // WTT-Content Backport AS Val Mod4
        ChamberCatchCheckHash,
    ];

    private static readonly int[] _checkToReloadOutHashes =
    [
        Animator.StringToHash("RELOAD OUT"),
        Animator.StringToHash("RELOAD OUT MAG"),
        Animator.StringToHash("MAG OUT"),
        905331964, // WTT-Content Backport AS Val Mod4
    ];

    private static readonly int[] _checkToReloadOutFastHashes =
    [
        Animator.StringToHash("RELOAD OUT ALL"),
        Animator.StringToHash("RELOAD OUT ALL MAG"),
        Animator.StringToHash("MAG OUT ALL"),
        1026108736, // AA-12
    ];

    public static bool IsMagazineCheckAnimation(int hash)
    {
        return _magCheckHashes.Contains(hash);
    }

    public static bool TryGetReloadOutHash(Animator animator, bool isFast, out int reloadOutHash)
    {
        var hashes = isFast ? _checkToReloadOutFastHashes : _checkToReloadOutHashes;

        foreach (var hash in hashes)
        {
            if (animator.HasState(FirearmsAnimator.HANDS_LAYER_INDEX, hash))
            {
                reloadOutHash = hash;
                return true;
            }
        }

        reloadOutHash = 0;
        return false;
    }
}
