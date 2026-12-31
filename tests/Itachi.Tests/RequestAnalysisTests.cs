using Itachi.Core.Cortex;

namespace Itachi.Tests;

public sealed class RequestAnalysisTests
{
    [Fact]
    public void Recognised_single_command_uses_direct_path()
    {
        var result = RequestAnalysis.Analyze("what time is it");
        Assert.Equal(RequestPath.Direct, result.Path);
        Assert.NotNull(result.Intent);
        Assert.Null(result.Steps);
    }

    [Fact]
    public void Unrecognised_request_is_left_for_deep_path()
    {
        var result = RequestAnalysis.Analyze("design a complete distributed AI platform");
        Assert.Equal(RequestPath.Deep, result.Path);
    }

    [Fact]
    public void Workflow_match_has_priority()
    {
        var result = RequestAnalysis.Analyze("run my morning routine", workflowMatched: true);
        Assert.Equal(RequestPath.Workflow, result.Path);
    }

    [Fact]
    public void Sequence_is_only_accepted_when_all_parts_are_recognised()
    {
        var result = RequestAnalysis.Analyze("open calculator and open notepad");
        Assert.True(result.Path is RequestPath.Sequence or RequestPath.Deep);
        if (result.Path == RequestPath.Sequence)
            Assert.InRange(result.Steps!.Count, 2, RequestAnalysis.MaximumSteps);
    }

    [Fact]
    public void A_sentence_asking_for_two_things_is_split_before_single_command_matching()
    {
        var result = RequestAnalysis.Analyze("set a timer for 10 minutes and remind me to call mom at 7");
        Assert.Equal(RequestPath.Sequence, result.Path);
        Assert.Equal(2, result.Steps!.Count);
    }

    [Fact]
    public void Null_input_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => RequestAnalysis.Analyze(null!));
    }
}
