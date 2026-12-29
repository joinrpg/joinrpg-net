using System.Runtime.CompilerServices;

namespace JoinRpg.TestHelpers;

/// <summary>
/// Потолок ожидания в <c>WaitForAssertion</c>, <c>WaitForState</c> и <c>WaitForElement</c>. По умолчанию у bUnit
/// это секунда, и на загруженной машине CI её не хватает. Прошедший тест потолка не ждёт, поэтому запас бесплатный.
/// Файл подключает ко всем проектам с bUnit <c>Directory.Build.targets</c>.
/// </summary>
internal static class BunitWaitTimeout
{
    [ModuleInitializer]
    public static void Initialize() => Bunit.BunitContext.DefaultWaitTimeout = TimeSpan.FromSeconds(30);
}
