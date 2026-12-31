using EFT;
using HarmonyLib;
using System;
using System.Reflection;

namespace FPVDroneModClient.Bots
{
    // Tells SAIN to let go of a bot a drone layer took over: otherwise its mover keeps walking him along (Senezh found
    // this first). By reflection, so SAIN isn't required. Without it this does nothing.
    public static class SainHandOff
    {
        private static bool _looked;
        private static MethodInfo _getSain;
        private static PropertyInfo _activeLayer;
        private static PropertyInfo _mover;
        private static MethodInfo _stop;
        private static object _none;

        public static void Release(BotOwner bot)
        {
            if (!_looked) Look();
            if (_getSain == null || bot == null) return;

            try
            {
                object[] args = { bot.ProfileId, null };
                if (!(bool)_getSain.Invoke(null, args) || args[1] == null) return;

                _activeLayer.SetValue(args[1], _none);
                object mover = _mover.GetValue(args[1]);
                if (mover != null) _stop.Invoke(mover, null);
            }
            catch (Exception ex)
            {
                _getSain = null;
                Plugin.Logger?.LogWarning($"SAIN no longer lets go of drone pilots: {ex}");
            }
        }

        private static void Look()
        {
            _looked = true;
            Type sain = AccessTools.TypeByName("SAIN.SAINEnableClass");
            if (sain == null) return;

            MethodInfo getSain = null;
            foreach (MethodInfo method in sain.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                ParameterInfo[] parameters = method.GetParameters();
                if (method.Name == "GetSAIN" && parameters.Length == 2 && parameters[0].ParameterType == typeof(string) && parameters[1].IsOut)
                    getSain = method;
            }

            Type component = getSain?.GetParameters()[1].ParameterType.GetElementType();
            _activeLayer = component?.GetProperty("ActiveLayer");
            _mover = component?.GetProperty("Mover");
            _stop = _mover?.PropertyType.GetMethod("Stop", Type.EmptyTypes);
            if (_activeLayer == null || !_activeLayer.CanWrite || _stop == null)
            {
                Plugin.Logger?.LogWarning("SAIN is here, but not as this mod knows it: drone pilots may not lie still.");
                return;
            }

            _none = System.Enum.ToObject(_activeLayer.PropertyType, 0);
            _getSain = getSain;
        }
    }
}
