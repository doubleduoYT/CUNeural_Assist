using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

using var game = ModuleDefinition.ReadModule(args[0]);
if (game.Mvid.ToString() != "fbc2c232-ba31-4bc7-8403-2bed0c9cf8de")
    throw new InvalidOperationException("Expected official 1.0.1");
void Check(string type, string name, params string[] required)
{
    var body = game.GetType(type).Methods.Single(m => m.Name == name).Body.Instructions;
    var found = new System.Collections.Generic.HashSet<string>();
    foreach (var i in body)
    {
        if (i.OpCode != OpCodes.Call || i.Operand is not MethodReference read ||
            read.DeclaringType.FullName != "UnityEngine.Input") continue;
        if (read.Name == "get_mousePosition") found.Add(read.Name);
        if (i.Previous?.Operand is MethodReference bind && bind.DeclaringType.Name == "KeyBinds" &&
            bind.Name == "GetBind" && i.Previous.Previous.OpCode == OpCodes.Ldstr &&
            read.Parameters.Count == 1 && read.Parameters[0].ParameterType.Name == "KeyCode")
            found.Add(read.Name + "/" + i.Previous.Previous.Operand);
    }
    foreach (var r in required)
        if (!found.Contains(r)) throw new InvalidOperationException(name + " missing " + r);
    Console.WriteLine($"{type}.{name} verified {required.Length} input patterns");
}
Check("PlayerCamera","HandleInput","get_mousePosition","GetKey/up","GetKey/left","GetKey/right","GetKey/down","GetKeyDown/jump","GetKey/jump","GetKeyUp/jump");
Check("PlayerCamera","HandleAttacks","GetKey/attack","GetKeyDown/attack");
Check("MinigameBase","GetMousePos","get_mousePosition");
Check("MinigameBase","UpdateHandVisuals","GetKey/attack","GetKeyDown/attack","GetKeyUp/attack");
