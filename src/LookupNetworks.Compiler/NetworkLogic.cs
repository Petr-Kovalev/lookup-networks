using LookupNetworks.Compiler.Circuits;
using LookupNetworks.Compiler.Code;
using LookupNetworks.Compiler.Networks;

namespace LookupNetworks.Compiler;

// A network as plain logic without lookups or counters. It always gives the same answers as the network.
public sealed class NetworkLogic
{
    private const int OperationsPerPart = 1_000;

    // The just-in-time compiler gives up optimizing methods that are much larger.
    private const int OperationsPerCSharpPart = 500;

    private readonly LogicCircuit _circuit;
    private readonly LogicSignal[] _classDigits;

    private NetworkLogic(int inputCount, LogicCircuit circuit, LogicSignal[] classDigits)
    {
        InputCount = inputCount;
        _circuit = circuit;
        _classDigits = classDigits;
        OperationCount = circuit.FindNeededNodes(classDigits).Count(index => circuit.Nodes[index].Operation != LogicOperation.Input);
    }

    public int InputCount { get; }

    public int OperationCount { get; }

    public static NetworkLogic Create(LookupNetwork network)
    {
        ArgumentNullException.ThrowIfNull(network);
        network.Validate();
        var (circuit, classDigits) = CircuitBuilder.Build(network);
        return new NetworkLogic(network.InputCount, circuit, classDigits);
    }

    public CompiledNetwork Compile()
    {
        return new CompiledNetwork(CreateMachineCode());
    }

    // Works on every computer, even if the machine code cannot run there.
    public void WriteMachineCode(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        CreateMachineCode().Save(stream);
    }

    public void WriteCSharp(TextWriter writer, string namespaceName, string className)
    {
        ArgumentNullException.ThrowIfNull(writer);
        var program = LogicProgram.Create(_circuit, _classDigits, CSharpWriter.RegisterCount, OperationsPerCSharpPart);
        CSharpWriter.Write(writer, program, InputCount, namespaceName, className);
    }

    private MachineCode CreateMachineCode()
    {
        var program = LogicProgram.Create(_circuit, _classDigits, MachineCodeWriter.RegisterCount, OperationsPerPart);
        return MachineCodeWriter.Write(program, InputCount);
    }
}
