using ModManager.Core.Activation;

namespace ModManager.Tests.Activation;

public class HiddenStartPolicyTests
{
    private static readonly TimeSpan Early = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Late = HiddenStartPolicy.Deadline;

    [Fact]
    public void A_shown_window_waits_for_the_person()
        => Assert.Equal(HiddenStartStep.Wait, HiddenStartPolicy.Next(shown: true, needsPerson: true, requestDone: true, launchCheckDone: true, busy: false, Late));

    [Fact]
    public void A_request_that_needs_the_person_shows_the_window()
        => Assert.Equal(HiddenStartStep.Show, HiddenStartPolicy.Next(shown: false, needsPerson: true, requestDone: false, launchCheckDone: false, busy: true, Early));

    [Fact]
    public void A_finished_request_with_its_check_done_exits()
        => Assert.Equal(HiddenStartStep.Exit, HiddenStartPolicy.Next(shown: false, needsPerson: false, requestDone: true, launchCheckDone: true, busy: false, Early));

    [Fact]
    public void A_finished_request_waits_for_its_launch_check()
        => Assert.Equal(HiddenStartStep.Wait, HiddenStartPolicy.Next(shown: false, needsPerson: false, requestDone: true, launchCheckDone: false, busy: false, Early));

    [Fact]
    public void Past_the_deadline_with_work_in_flight_shows_the_window()
        => Assert.Equal(HiddenStartStep.Show, HiddenStartPolicy.Next(shown: false, needsPerson: false, requestDone: false, launchCheckDone: false, busy: true, Late));

    [Fact]
    public void Past_the_deadline_with_nothing_in_flight_exits()
        => Assert.Equal(HiddenStartStep.Exit, HiddenStartPolicy.Next(shown: false, needsPerson: false, requestDone: true, launchCheckDone: false, busy: false, Late));

    [Fact]
    public void Before_the_deadline_an_unfinished_request_waits()
        => Assert.Equal(HiddenStartStep.Wait, HiddenStartPolicy.Next(shown: false, needsPerson: false, requestDone: false, launchCheckDone: false, busy: true, Early));

    // The watchdog arms before the first load: a load or a request that never finishes shows 626 at the deadline,
    // never leaves it hidden for good and never exits under the request.
    [Fact]
    public void Past_the_deadline_an_unfinished_request_shows_the_window_even_when_nothing_is_busy()
        => Assert.Equal(HiddenStartStep.Show, HiddenStartPolicy.Next(shown: false, needsPerson: false, requestDone: false, launchCheckDone: false, busy: false, Late));
}
