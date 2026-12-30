# ViewModelPlus Modification Plan (Convention-Based `HandleException`)

## 1. Confirmed Design Decisions

1. **Form 1 keeps `try / finally`:** No `catch` block is emitted when there is no `HandleException`, so exceptions propagate to the caller while `IsRunning` and `IsBusy` still reset cleanly in `finally`.
2. **Non-nullable `out string message`:** Suppression happens when the returned string is `null` or empty (`!string.IsNullOrEmpty(__msg)`).
3. **Exact namespace match only:** `static class ViewModelPlusGlobals` must be declared in the exact same namespace as the ViewModel (no walking parent namespaces).
4. **Minimal `[NotifyTask]`:** Keep `NotifyTaskAttribute` and `AsyncTaskDescriptor` minimal (no `AffectsIsBusy`, `ClearsError`, or `AsyncTaskErrorSource`).
5. **No `Dispatch` hook:** Assume `[NotifyTask]` calls run on the UI thread; no marshalling delegate is generated.

---

## 2. Exception-Handler Discovery & Resolution Contract

### 2.1 Accepted `HandleException` Signatures

| Scope | Allowed Signatures | Behavior |
| :--- | :--- | :--- |
| **ViewModel class** *(instance or `static`; `private`, `protected`, `internal`, or `public`)* | `void HandleException(Exception ex)` | Form 2 — catch & call, no error properties |
| | `void HandleException(Exception ex, out string message)` | Form 3 — catch, call, set `AsyncTaskExceptionMessage` (if non-empty) |
| | `void HandleException(TException ex)` | Form 4 (void) — catch `TException` & call |
| | `void HandleException(TException ex, out string message)` | Form 4 (message) — catch `TException`, call, set `AsyncTaskExceptionMessage` (if non-empty) |
| **`static class ViewModelPlusGlobals`** *(exact same namespace as the ViewModel; `public` or `internal`)* | Any of the 4 signatures above (`static`) | Form 5 — same behavior as Forms 2–4 |

* **Not matching any of the above:** Form 1 (no `catch` blocks, no `AsyncTaskExceptionMessage`, no `AsyncTaskErrorExists`).
* **Type constraint:** `TException` must equal or derive from `System.Exception`.

### 2.2 Precedence, Merging & Sorting Rules

1. **Merge global + local by exact `TException` type:**
   * Start with handlers found on `ViewModelPlusGlobals` in the ViewModel's exact namespace.
   * Overlay handlers found on the ViewModel itself: if the ViewModel defines a handler for the **exact same `TException`**, the local handler **replaces** the global one. Non-overlapping exception types from both are kept.
2. **Duplicate check within a single scope:**
   * Declaring both `void HandleException(FooException ex)` and `void HandleException(FooException ex, out string message)` in the same class is rejected with diagnostic **`VM024`**.
3. **Inheritance sorting (prevents `CS0160`):**
   * Sort merged handlers from **most-derived to least-derived** exception type (`InheritanceDepth` descending, breaking ties deterministically by `ExceptionTypeFullName`).
   * `global::System.Exception`, if present, is always the **final** `catch` block.
4. **Error property generation:**
   * Let `HasErrorMessageProperty = ExceptionHandlers.Any(h => h.HasOutMessage)`.
   * `false` (Forms 1, 2, or Form 4/5 with only `void` handlers): **do not emit** `AsyncTaskExceptionMessage` or `AsyncTaskErrorExists`.
   * `true` (at least one resolved handler uses `out string`): **emit** `AsyncTaskExceptionMessage` and `AsyncTaskErrorExists`.
5. **Suppression:**
   * Inside `catch` blocks that pass `out string`, assign `__pendingError = __msg` only when `!string.IsNullOrEmpty(__msg)`.
   * Void `HandleException(OperationCanceledException ex)` catches and suppresses cancellation without setting any error property.
6. **Type qualification:**
   * Always emit `global::` fully qualified names for `TException` and `ViewModelPlusGlobals` in generated code so namespaces referenced only by `ViewModelPlusGlobals` still compile.

---

## 3. Generated Code Specification

### 3.1 Form 1 (No `HandleException`)

No `catch` blocks, no `AsyncTaskExceptionMessage`, no `AsyncTaskErrorExists`. Uses `try / finally` and `Interlocked` ref-counting:

```csharp
private int __LoadRunningCount;

public async Task Load()
{
    if (System.Threading.Interlocked.Increment(ref __LoadRunningCount) == 1)
        LoadIsRunning = true;

    try
    {
        await load();
    }
    finally
    {
        if (System.Threading.Interlocked.Decrement(ref __LoadRunningCount) == 0)
            LoadIsRunning = false;
    }
}
```

### 3.2 Form 2 (Void `HandleException` Only — Local or Global)

Emits `catch` blocks in inheritance order calling local or `global::<Ns>.ViewModelPlusGlobals.HandleException(__ex)`. No `AsyncTaskExceptionMessage` or `AsyncTaskErrorExists` generated:

```csharp
public async Task Load()
{
    if (System.Threading.Interlocked.Increment(ref __LoadRunningCount) == 1)
        LoadIsRunning = true;

    try
    {
        await load();
    }
    catch (global::System.OperationCanceledException __ex)
    {
        global::QareebApp.ViewModel.ViewModelPlusGlobals.HandleException(__ex);
    }
    catch (global::System.Exception __ex)
    {
        HandleException(__ex);
    }
    finally
    {
        if (System.Threading.Interlocked.Decrement(ref __LoadRunningCount) == 0)
            LoadIsRunning = false;
    }
}
```

### 3.3 Forms 3, 4 & 5 (At Least One `out string` Handler)

`finally` resets `LoadIsRunning` / `IsBusy` **before** `AsyncTaskExceptionMessage` is assigned, guaranteeing the busy overlay closes before the error overlay opens:

```csharp
public async Task Load()
{
    if (System.Threading.Interlocked.Increment(ref __LoadRunningCount) == 1)
    {
        if (__asyncTaskExceptionMessage is not null)
            AsyncTaskExceptionMessage = null;
        LoadIsRunning = true;
    }

    string? __pendingError = null;
    try
    {
        await load();
    }
    catch (global::System.OperationCanceledException __ex)
    {
        global::QareebApp.ViewModel.ViewModelPlusGlobals.HandleException(__ex);
    }
    catch (global::Api.ApiException __ex)
    {
        HandleException(__ex, out var __msg);
        if (!string.IsNullOrEmpty(__msg))
            __pendingError = __msg;
    }
    catch (global::System.Exception __ex)
    {
        global::QareebApp.ViewModel.ViewModelPlusGlobals.HandleException(__ex, out var __msg);
        if (!string.IsNullOrEmpty(__msg))
            __pendingError = __msg;
    }
    finally
    {
        if (System.Threading.Interlocked.Decrement(ref __LoadRunningCount) == 0)
            LoadIsRunning = false;
    }

    if (__pendingError is not null)
        AsyncTaskExceptionMessage = __pendingError;
}
```

* **`Task<T>` return types:** Declare `T __result = default!;` before `try`, assign `__result = await original(...);` inside `try`, set `AsyncTaskExceptionMessage = __pendingError;` after `finally` if non-null, and `return __result;`. (Unifies the duplicated `Task` / `Task<T>` blocks in `VMTemplate.tt`.)
* **Single, change-guarded `AsyncTaskExceptionMessage` & `AsyncTaskErrorExists`:**

```csharp
private string? __asyncTaskExceptionMessage;
public string? AsyncTaskExceptionMessage
{
    get => __asyncTaskExceptionMessage;
    set
    {
        if (__asyncTaskExceptionMessage == value)
            return;
        var wasError = __asyncTaskExceptionMessage is not null;
        var isError = value is not null;
        __asyncTaskExceptionMessage = value;
        OnPropertyChanged(nameof(AsyncTaskExceptionMessage));
        // Emit OnPropertyChanged(...) for [DependsOn(nameof(AsyncTaskExceptionMessage))]
        if (wasError != isError)
        {
            OnPropertyChanged(nameof(AsyncTaskErrorExists));
            // Emit OnPropertyChanged(...) for [DependsOn(nameof(AsyncTaskErrorExists))]
        }
    }
}

public bool AsyncTaskErrorExists
{
    get => __asyncTaskExceptionMessage is not null;
    set
    {
        if (!value)
            AsyncTaskExceptionMessage = null;
    }
}
```

* **`<Task>IsRunning` and `IsBusy`:** Both use `private set`.

---

## 4. File-by-File Changes

### 4.1 New: `ParsedEntities/ExceptionHandlerDescriptor.cs`
Create a value-equatable `sealed record` (no `ISymbol` references, preserving Roslyn incremental caching):

```csharp
namespace ViewModelPlus.ParsedEntities
{
    internal sealed record ExceptionHandlerDescriptor
    {
        public string ExceptionTypeFullName { get; set; } = string.Empty;
        public int InheritanceDepth { get; set; }
        public bool HasOutMessage { get; set; }
        public bool IsFromGlobals { get; set; }
        public string? GlobalsClassFullName { get; set; }
        public bool IsStatic { get; set; }
        public string MethodName { get; set; } = "HandleException";
    }
}
```

### 4.2 `Generator.cs`
* Add a provider for `HandleException` methods on `[ExtendViewModel]` classes (scanning `INamedTypeSymbol.GetMembers("HandleException")` from `viewModelClassProvider` / `CompilationProvider` so handlers declared in separate `partial class` files are always discovered).
* Add a `globalsHandlerProvider` using `CompilationProvider` + `compilation.GetTypeByMetadataName($"{ns}.ViewModelPlusGlobals")` (exact namespace match only).
* Combine both handler collections into `viewModelsWithTasks` and pass them into `ViewModelAnalyzer`.
* Register a diagnostic pass emitting `VM023`–`VM026`.

### 4.3 `GeneratorUtils.cs`
* Add helpers to validate a `HandleException` `IMethodSymbol`:
  * `ReturnsVoid == true`
  * 1 parameter (`TException ex`) or 2 parameters (`TException ex, out string message` with `RefKind.Out` and `SpecialType.System_String`)
  * `TException` equals or derives from `System.Exception`
  * Accessibility check for `ViewModelPlusGlobals` (`Public` or `Internal`)
* Add `GetExceptionInheritanceDepth(INamedTypeSymbol type)` walking `BaseType` up to `System.Exception`.
* Tighten `IsValidAsyncTask` so `returnTypeName` checks `Task` / `Task<...>` (avoiding false positives like `TaskResult`).

### 4.4 `ViewModelAnalyzer.cs`
* Accept `EquatableSet<ExceptionHandlerDescriptor>` for local and global handlers.
* Add `GetResolvedExceptionHandlers()` returning the merged, inheritance-sorted `IReadOnlyList<ExceptionHandlerDescriptor>` (local overrides global by exact `ExceptionTypeFullName`; `System.Exception` last).
* Expose `bool HasErrorMessageProperty => GetResolvedExceptionHandlers().Any(h => h.HasOutMessage);`.

### 4.5 `VMTemplateData.cs`
* Expose `ExceptionHandlers` (`IReadOnlyList<ExceptionHandlerDescriptor>`) and `HasErrorMessageProperty` (`bool`).
* Guard `dotIndex == -1` for global-namespace ViewModels when splitting `FullClassName`.

### 4.6 `VMTemplate.tt` → regenerate `VMTemplate.cs`
* Remove all per-task `*TaskExceptionMessage` fields/properties and the broken `+"Exception"` dependency lookup.
* Unify `Task` and `Task<T>` wrapper blocks around Forms 1 / 2 / 3–5 using `try / finally`, `Interlocked` ref-count, and `global::`-qualified `catch` blocks.
* Change `<Task>IsRunning` and `IsBusy` setters to `private set`.
* Gate `AsyncTaskExceptionMessage` and `AsyncTaskErrorExists` emission behind `HasErrorMessageProperty`.
* Replace `AsyncTaskExceptionMessage` and `AsyncTaskErrorExists` setters with the change-guarded version in Section 3.3 (fixing double notification and supporting `[DependsOn(nameof(AsyncTaskErrorExists))]`).

### 4.7 Unchanged Files
* `AsyncTaskDescriptor.cs` — no changes required.
* `NotifiedTask.cs` — no changes required.
* `ViewModelClass.cs` — no changes required.

---

## 5. Diagnostics

| Code | Severity | Condition |
| :--- | :--- | :--- |
| **`VM023`** | Error | `HandleException` is not `void`, its first parameter does not derive from `System.Exception`, or its second parameter is not `out string`. |
| **`VM024`** | Error | Duplicate `HandleException` for the same `TException` in the same class (e.g., both void and `out string` overloads). |
| **`VM025`** | Error | `HandleException` in `ViewModelPlusGlobals` is not accessible from the ViewModel (e.g., `private`). |
| **`VM026`** | Warning | `ViewModelPlusGlobals` exists in the ViewModel's namespace but is not `static`. |

---

## 6. Verification Checklist

1. **Form 1 (no handler):** No `catch` block, no `AsyncTaskExceptionMessage`, no `AsyncTaskErrorExists`; exception propagates while `IsRunning` and `IsBusy` reset in `finally`.
2. **Form 2 (void `HandleException(Exception)`):** Calls handler; no error properties generated.
3. **Form 3 (`HandleException(Exception, out string)`):** Resets `IsBusy` **before** setting `AsyncTaskExceptionMessage`; `AsyncTaskErrorExists` notifies once (`false → true`).
4. **Form 4 (multiple `TException`s, mixed void & `out string`):** Most-derived `catch` precedes base class; `catch (Exception)` is emitted last only if a catch-all overload exists; unmatched exceptions propagate while `IsBusy` resets.
5. **Form 5 (`ViewModelPlusGlobals`):** Exact namespace match only; local handler overrides global handler for the exact same `TException` while keeping non-overlapping global handlers.
6. **Suppression:** Returning `""` or `null` via `out string`, or using a void `HandleException(OperationCanceledException)`, leaves `AsyncTaskErrorExists == false`.
7. **Re-entrancy & overlap:** Concurrent calls to the same task keep `<Task>IsRunning` and `IsBusy` `true` until all complete.
8. **`Task<T>` failure path:** Sets `AsyncTaskExceptionMessage` (if non-empty) and returns `default!`.
9. **Error setter discipline:** `AsyncTaskErrorExists = false` clears `AsyncTaskExceptionMessage` and fires `AsyncTaskErrorExists` once; `AsyncTaskErrorExists = true` is a no-op; `"A" → "B"` fires `AsyncTaskExceptionMessage` once and `AsyncTaskErrorExists` zero times; `[DependsOn(nameof(AsyncTaskErrorExists))]` notifies properly.
10. **Diagnostics & partial files:** `VM023`–`VM026` trigger as expected, and `HandleException` in a separate `partial class` file is discovered and regenerated.