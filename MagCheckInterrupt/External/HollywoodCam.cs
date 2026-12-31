using MagCheckInterrupt.Utils;

namespace MagCheckInterrupt.External;

public static class HollywoodCam
{
    public static bool IsPresent { get; private set; }

    public static void Init()
    {
        L.Info("Initializing HollywoodCam compatibility");

        IsPresent = true;
    }
}
