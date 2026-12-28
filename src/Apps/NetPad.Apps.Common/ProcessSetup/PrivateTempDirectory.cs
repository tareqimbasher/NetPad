using NetPad.Configuration;

namespace NetPad.Apps.ProcessSetup;

/// <summary>
/// Creates NetPad's temp folder so only the current user can use it, before anything is written there. NetPad loads
/// assemblies from this folder and keeps its access token in it, so the process must not start if this fails.
/// </summary>
public class PrivateTempDirectory : IProcessSetupStep
{
    public void ApplyToCurrentProcess()
    {
        FileSystemUtil.CreatePrivateDirectory(AppDataProvider.TempDirectoryPath.Path);
    }
}
