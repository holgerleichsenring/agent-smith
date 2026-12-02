namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-01-9351b: a person who makes a PoC or changes who does — their principal (the 'sub', as Poc.Owner holds
/// it) and what they are called.</summary>
public sealed record PocPerson(string Principal, string Name);
