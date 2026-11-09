using emMDee.Services;
using Xunit;

namespace emMDee.Tests;

/// <summary>
/// Task checkboxes are named by position, so the service must find exactly the markers the
/// renderer turns into checkboxes, and refuse whenever its count or the clicked marker's
/// state disagrees with what the page showed.
/// </summary>
public sealed class TaskListServiceTests
{
    [Fact]
    public void Ticks_the_named_task_and_nothing_else()
    {
        var md = "# Todo\n\n- [ ] one\n- [ ] two\n- [x] three\n";

        var result = TaskListService.Toggle(md, index: 1, total: 3, wasChecked: false, check: true);

        Assert.True(result.Applied);
        Assert.Equal("# Todo\n\n- [ ] one\n- [x] two\n- [x] three\n", result.Markdown);
    }

    [Fact]
    public void Unticks_an_uppercase_x()
    {
        var md = "* [X] done\r\n";

        var result = TaskListService.Toggle(md, 0, 1, wasChecked: true, check: false);

        Assert.True(result.Applied);
        Assert.Equal("* [ ] done\r\n", result.Markdown);
    }

    [Fact]
    public void Finds_ordered_nested_and_quoted_tasks()
    {
        var md = "1. [ ] a\n   - [x] b\n> - [ ] c\n+ [ ] d";

        var markers = TaskListService.FindMarkers(md);

        Assert.Equal(new[] { false, true, false, false }, markers.Select(m => m.Checked));
        Assert.All(markers, m => Assert.Equal('[', md[m.StateIndex - 1]));
    }

    [Fact]
    public void Skips_markers_inside_fenced_code()
    {
        var md = "- [ ] real\n\n```md\n- [ ] example\n```\n\n~~~\n- [x] example\n~~~\n- [ ] also real\n";

        var markers = TaskListService.FindMarkers(md);

        Assert.Equal(2, markers.Count);
    }

    [Fact]
    public void Ignores_brackets_that_are_not_tasks()
    {
        // No space after the bracket, no list marker, or a link: none render as checkboxes.
        var md = "- [ ]\n[ ] loose\n- [x]done\n- [link](x)\n- text [ ] later\n";

        Assert.Empty(TaskListService.FindMarkers(md));
    }

    [Fact]
    public void Matches_the_renderer_on_a_mixed_document()
    {
        // marked 15 renders exactly six task checkboxes for this document.
        var md = "# T\n\n- [ ] one\n- [x] two\n  - [ ] nested\n\n1. [ ] loose a\n\n2. [X] loose b\n\n"
               + "> - [ ] quoted\n\n```\n- [ ] code\n```\n- [ ]\n- [x]done\n";

        var markers = TaskListService.FindMarkers(md);

        Assert.Equal(new[] { false, true, false, false, true, false }, markers.Select(m => m.Checked));
    }

    [Fact]
    public void Refuses_when_the_count_disagrees_with_the_page()
    {
        var md = "- [ ] one\n- [ ] two\n";

        var result = TaskListService.Toggle(md, 0, total: 3, wasChecked: false, check: true);

        Assert.False(result.Applied);
        Assert.Null(result.Markdown);
    }

    [Fact]
    public void Refuses_when_the_task_changed_on_disk()
    {
        var md = "- [x] one\n";

        var result = TaskListService.Toggle(md, 0, 1, wasChecked: false, check: true);

        Assert.False(result.Applied);
    }

    [Fact]
    public void Refuses_an_out_of_range_index()
    {
        Assert.False(TaskListService.Toggle("- [ ] one\n", 1, 1, false, true).Applied);
        Assert.False(TaskListService.Toggle("- [ ] one\n", -1, 1, false, true).Applied);
    }
}
