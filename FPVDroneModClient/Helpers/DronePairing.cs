using System;
using System.Collections.Generic;

namespace FPVDroneModClient.Helpers
{
    // Which drone becomes yours when yours is gone (George's dev copy, 2026-12-15, docs/pairing-and-goggles.md):
    // the last one picked or dropped that can still be flown. No game types, so the checks can test it.
    public static class DronePairing
    {
        public static T PickNext<T>(IList<T> paired, Func<T, bool> usable) where T : class
        {
            if (paired == null || usable == null)
            {
                return null;
            }

            for (int i = paired.Count - 1; i >= 0; i--)
            {
                T candidate = paired[i];
                if (candidate != null && usable(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }
    }
}
