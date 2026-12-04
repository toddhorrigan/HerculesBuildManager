using HerculesBuildManager.Core;

// Program intentionally contains only the process entry point.  Application logic
// lives in focused classes so the build, backup, UI, and recovery code can be
// reviewed and tested independently.
return await new Application().RunAsync(args);
