using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace LookupNetworks.Compiler.Code;

internal sealed class ExecutableMemory : IDisposable
{
    private readonly MemoryMappedViewAccessor _view;
    private readonly Function _function;

    // No view can be written and executed at the same time.
    internal ExecutableMemory(byte[] instructions)
    {
        using var file = MemoryMappedFile.CreateNew(null, instructions.Length, MemoryMappedFileAccess.ReadWriteExecute);
        using (var stream = file.CreateViewStream(0, instructions.Length, MemoryMappedFileAccess.ReadWrite))
        {
            stream.Write(instructions);
        }

        _view = file.CreateViewAccessor(0, instructions.Length, MemoryMappedFileAccess.ReadExecute);
        _function = Marshal.GetDelegateForFunctionPointer<Function>(_view.SafeMemoryMappedViewHandle.DangerousGetHandle());
    }

    internal void Run(ReadOnlySpan<Vector256<ulong>> inputs, Span<Vector256<ulong>> slots, Span<Vector256<ulong>> scratch, int batchCount)
    {
        // Native calls refuse references to vectors, but accept those to their lanes.
        _function(
            in MemoryMarshal.GetReference(MemoryMarshal.Cast<Vector256<ulong>, ulong>(inputs)),
            ref MemoryMarshal.GetReference(MemoryMarshal.Cast<Vector256<ulong>, ulong>(slots)),
            ref MemoryMarshal.GetReference(MemoryMarshal.Cast<Vector256<ulong>, ulong>(scratch)),
            batchCount,
            _view.SafeMemoryMappedViewHandle);
    }

    void IDisposable.Dispose()
    {
        _view.Dispose();
    }

    // The instructions ignore the handle, but as an argument it stays open until the call returns, even if another thread disposes of it.
    private delegate void Function(in ulong inputs, ref ulong slots, ref ulong scratch, int batchCount, SafeHandle handle);
}
