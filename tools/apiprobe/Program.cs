using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

string hostDir = @"E:\Arietta\app";
AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
{
    var name = new AssemblyName(e.Name).Name + ".dll";
    var local = Path.Combine(hostDir, name);
    if (File.Exists(local)) return Assembly.LoadFrom(local);
    return null;
};

var asm = Assembly.LoadFrom(Path.Combine(hostDir, "Arietta.dll"));
var module = asm.ManifestModule;

// Build a proper opcode table via dynamic emit
var opCodes = new System.Collections.Generic.Dictionary<byte, (OpCode Op, int Len)>();
foreach (var f in typeof(OpCodes).GetFields(BindingFlags.Public|BindingFlags.Static))
{
    if (f.GetValue(null) is OpCode oc && oc.Size > 0)
    {
        opCodes[(byte)(oc.Value & 0xFF)] = (oc, oc.Size);
    }
}

foreach (var t in asm.GetTypes())
{
    if (t.FullName != null && (t.FullName == "Arietta.Features.GameLauncher.GameAccountSwitcher" || t.FullName == "Arietta.Features.GamePacks.PackCommunityPage"))
    {
        Console.WriteLine("===== " + t.FullName);
        foreach (var m in t.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly))
        {
            if (m.IsSpecialName) continue;
            if (!(m.Name.Contains("Account") || m.Name.Contains("Pack") || m.Name.Contains("Switch") || m.Name.Contains("Gacha") || m.Name.Contains("Import") || m.Name.Contains("Export") || m.Name.Contains("LoadModel"))) continue;
            var body = m.GetMethodBody();
            if (body == null) continue;
            var il = body.GetILAsByteArray();
            var strings = Decode(il, module, opCodes);
            Console.WriteLine($"  -- {m.Name} : [{string.Join(" | ", strings)}]");
        }
    }
}

static string[] Decode(byte[] il, Module module, System.Collections.Generic.Dictionary<byte,(OpCode Op,int Len)> opCodes)
{
    var result = new System.Collections.Generic.List<string>();
    int i = 0;
    while (i < il.Length)
    {
        byte b = il[i];
        OpCode op;
        int opLen;
        int operandLen;
        if (b == 0xFE && i + 1 < il.Length)
        {
            int key = il[i+1];
            // two-byte opcodes: 0xFE xx
            var found = opCodes.Values.FirstOrDefault(v => v.Op.Value == (0xFE00 | key) || (v.Op.Value & 0xFF) == key);
            if (found.Op != null) { op = found.Op; opLen = 2; }
            else { i += 2; continue; }
        }
        else if (opCodes.TryGetValue(b, out var e)) { op = e.Op; opLen = e.Len; }
        else { i += 1; continue; }

        switch (op.OperandType)
        {
            case OperandType.InlineNone: operandLen = 0; break;
            case OperandType.ShortInlineI: case OperandType.ShortInlineVar: case OperandType.ShortInlineBrTarget: operandLen = 1; break;
            case OperandType.InlineVar: operandLen = 2; break;
            case OperandType.InlineI: case OperandType.InlineBrTarget: case OperandType.InlineSwitch: case OperandType.ShortInlineR: case OperandType.InlineField: case OperandType.InlineMethod: case OperandType.InlineType: case OperandType.InlineTok: case OperandType.InlineString: case OperandType.InlineSig: operandLen = 4; break;
            case OperandType.InlineR: case OperandType.InlineI8: operandLen = 8; break;
            default: operandLen = 0; break;
        }
        if (op.OperandType == OperandType.InlineSwitch && i + opLen + 4 <= il.Length)
        {
            int n = il[i+opLen] | (il[i+opLen+1]<<8) | (il[i+opLen+2]<<16) | (il[i+opLen+3]<<24);
            operandLen = 4 + n * 4;
        }
        if (op.OperandType == OperandType.InlineString && i + opLen + 4 <= il.Length)
        {
            int token = il[i+opLen] | (il[i+opLen+1]<<8) | (il[i+opLen+2]<<16) | (il[i+opLen+3]<<24);
            try { result.Add(module.ResolveString(token)); } catch { }
        }
        i += opLen + operandLen;
    }
    return result.Distinct().ToArray();
}
