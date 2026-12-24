# Übersetzt PetMotion.fx nach PetMotion.ps. Der Übersetzer gehört zu Windows, ein SDK ist nicht nötig.
$ErrorActionPreference = 'Stop'

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

[ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IBlob
{
    [PreserveSig] IntPtr GetBufferPointer();
    [PreserveSig] IntPtr GetBufferSize();
}

public static class ShaderCompiler
{
    private const uint OptimizationLevel3 = 1 << 15;

    [DllImport("d3dcompiler_47.dll")]
    private static extern int D3DCompile(byte[] source, IntPtr length, [MarshalAs(UnmanagedType.LPStr)] string name, IntPtr defines,
        IntPtr include, [MarshalAs(UnmanagedType.LPStr)] string entry, [MarshalAs(UnmanagedType.LPStr)] string target,
        uint flags, uint effectFlags, out IBlob code, out IBlob errors);

    public static byte[] Compile(byte[] source, string name)
    {
        IBlob code, errors;
        int result = D3DCompile(source, (IntPtr)source.Length, name, IntPtr.Zero, IntPtr.Zero, "main", "ps_3_0", OptimizationLevel3, 0, out code, out errors);
        if (result < 0) throw new InvalidOperationException(errors == null ? "Fehler " + result.ToString("X8") : Marshal.PtrToStringAnsi(errors.GetBufferPointer()));
        var bytes = new byte[(int)code.GetBufferSize()];
        Marshal.Copy(code.GetBufferPointer(), bytes, 0, bytes.Length);
        return bytes;
    }
}
'@

$source = Join-Path $PSScriptRoot 'PetMotion.fx'
$target = Join-Path $PSScriptRoot 'PetMotion.ps'
[IO.File]::WriteAllBytes($target, [ShaderCompiler]::Compile([IO.File]::ReadAllBytes($source), 'PetMotion.fx'))
"$target ($((Get-Item $target).Length) Bytes)"
