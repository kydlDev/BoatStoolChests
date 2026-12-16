// ExampleRules.cs - pure rules of the example value: range check and clamping.

using BoatStoolChests.Core;
using KydlCore.Core;

namespace BoatStoolChests.Features.Example.Domain;

/// <summary>
///     EXAMPLE domain rule (template; replace with the mod's real rules). Pure: facts in, decision out - no Unity /
///     Valheim / KydlCore types, no ModLog (the guard test ArchitectureRulesTests checks it), so every branch is
///     unit-tested (tests/Unit/ExampleRulesTests.cs).
/// </summary>
internal static class ExampleRules
{
    internal const float Min = 0f, Max = 10f, Default = 5f;
    internal const string NotANumber = "not a number", Clamped = "clamped into range", InRange = "in range";

    /// Expected outcome: Success with the value inside [Min, Max] (reason says whether it was clamped); Rejected for
    /// NaN / infinity.
    internal static OperationResponse<float> Decide(float requested)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ExampleRules.Decide(requested={RuleLog.Shown(requested)})");
        }

        if (float.IsNaN(requested) || float.IsInfinity(requested))
        {
            var notANumberResponse = OperationResponse<float>.Rejected(NotANumber);
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"ExampleRules.Decide: returns {RuleLog.Shown(notANumberResponse)} (line 19)");
            }

            return notANumberResponse;
        }

        // Sonar S1244: decided by the comparison, not by float equality
        bool clamped = requested < Min || requested > Max;
        float value = requested;
        if (requested < Min)
        {
            value = Min;
        }
        else if (requested > Max)
        {
            value = Max;
        }
        else
        {
            // inside the range: the requested value stays as it is
        }

        {
            var decidedResponse = OperationResponse<float>.Success(value, clamped ? Clamped : InRange);
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"ExampleRules.Decide: returns {RuleLog.Shown(decidedResponse)} (line 22)");
            }

            return decidedResponse;
        }
    }
}
