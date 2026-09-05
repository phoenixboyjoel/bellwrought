// Bellwrought.Core — test assemblies may reach internal test hooks (GameFlow.SetStateForTests / SetSaveRootForTests).
// Gated on UNITY_INCLUDE_TESTS (defined by the Editor for every assembly, never by a player build) so the test-assembly
// name literals never reach a Release player and verify_release.ps1's string scan for `Bellwrought.Tests` stays meaningful.
// compile_offline.ps1 defines UNITY_INCLUDE_TESTS for the whole plan whenever a test asmdef is part of it.
#if UNITY_INCLUDE_TESTS
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Bellwrought.Tests.EditMode")]
[assembly: InternalsVisibleTo("Bellwrought.Tests.PlayMode")]
[assembly: InternalsVisibleTo("Bellwrought.Tests.Fixtures")]
#endif
