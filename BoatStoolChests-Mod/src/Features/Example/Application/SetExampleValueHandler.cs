// SetExampleValueHandler.cs - handles SetExampleValueCommand: ExampleRules decide, the executor applies.

using System;
using BoatStoolChests.Core;
using BoatStoolChests.Features.Example.Domain;
using BoatStoolChests.Features.Example.Execution;
using KydlCore.Core;

namespace BoatStoolChests.Features.Example.Application;

/// <summary>
///     EXAMPLE handler: pipeline (validation steps, then the domain decision) -> executor (the side effect). Built
///     once; Handle allocates nothing beyond the trace line while debug is on. Game-free: tested with a fake ownership
///     + a recording action (tests/Integration).
/// </summary>
internal sealed class SetExampleValueHandler : ICommandHandler<SetExampleValueCommand, float>
{
    internal const string NoCommand = "no command";
    private readonly ExampleValueExecutor _executor;
    private readonly OperationPipeline<SetExampleValueCommand, float> _pipeline;

    internal SetExampleValueHandler(ExampleValueExecutor executor, Action<string> trace)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SetExampleValueHandler.SetExampleValueHandler(executor" +
                            $"={RuleLog.Shown(executor)}, trace={RuleLog.Shown(trace)})");
        }

        if (executor == null)
        {
            throw new ArgumentNullException(nameof(executor));
        }

        _executor = executor;
        _pipeline = new OperationPipeline<SetExampleValueCommand, float>("SetExampleValu" +
                                                                         "e", c => ExampleRules.Decide(c.Requested))
            .Validate("command given", c => ValidationResult.RejectUnless(c != null, NoCommand));
        _pipeline.Trace = trace;
    }

    /// Expected outcome: the executor's response when the rules accept the value, else the rules' Rejected / Ignored
    /// response.
    public OperationResponse<float> Handle(SetExampleValueCommand command)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SetExampleValueHandler.Handle(command={RuleLog.Shown(command)})");
        }

        OperationResponse<float> decision = _pipeline.Run(command);
        {
            OperationResponse<float> handled = decision.IsSuccess ? _executor.Apply(decision.Value) : decision;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"SetExampleValueHandler.Handle: returns {RuleLog.Shown(handled)} (line 34)");
            }

            return handled;
        }
    }
}
