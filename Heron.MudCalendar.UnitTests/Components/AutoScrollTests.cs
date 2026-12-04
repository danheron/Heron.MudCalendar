using FluentAssertions;
using Heron.MudCalendar.UnitTests.Viewer.TestComponents.Calendar;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Heron.MudCalendar.UnitTests.Components;

public class AutoScrollTests : BunitTest
{
    private const int PixelsPerHour = 72; // Default settings are 30 minute intervals of 36px, so 72px per hour
    private static readonly DateTime Wednesday = new(2025, 1, 15);
    private BunitJSModuleInterop _module = null!;

    public override void Setup()
    {
        base.Setup();
        _module = Context.JSInterop.SetupModule("./_content/Heron.MudCalendar/Heron.MudCalendar.min.js");
        _module.Mode = JSRuntimeMode.Loose;
    }

    [Test]
    public void AutoScrollToFirstItemDayView()
    {
        Render([Item(Wednesday, 14), Item(Wednesday, 9.5), Item(Wednesday.AddDays(1), 6)], CalendarView.Day);
        LastScroll().Should().Be((int)(9.5 * PixelsPerHour));
    }

    [Test]
    public void AutoScrollToFirstItemWeekView()
    {
        // Item on Monday is first in the week, but item on Friday starts earlier in the day
        Render([Item(Wednesday.AddDays(-2), 15), Item(Wednesday.AddDays(2), 7), Item(Wednesday, 11)]);
        LastScroll().Should().Be(7 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollToFirstItemWorkWeekView()
    {
        Render([Item(Wednesday, 13), Item(Wednesday.AddDays(1), 6.5)], CalendarView.WorkWeek);
        LastScroll().Should().Be((int)(6.5 * PixelsPerHour));
    }

    [Test]
    public void AutoScrollIgnoresAllDayItems()
    {
        Render([Item(Wednesday, 5, allDay: true), Item(Wednesday, 10)], CalendarView.Day);
        LastScroll().Should().Be(10 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollIgnoresItemsFromPreviousDay()
    {
        // Item starts on Tuesday evening and runs into Wednesday
        var overnight = new CalendarItem { Start = Wednesday.AddDays(-1).AddHours(22), End = Wednesday.AddHours(2), Text = "Overnight" };
        Render([overnight, Item(Wednesday, 10)], CalendarView.Day);
        LastScroll().Should().Be(10 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollIgnoresItemsOutsideVisibleTimes()
    {
        // Visible from 08:00, so the item at 06:00 is not rendered. The item at 10:00 is 2 hours into the visible day.
        Render([Item(Wednesday, 6), Item(Wednesday, 10)], CalendarView.Day, minVisibleTime: new TimeOnly(8, 0));
        LastScroll().Should().Be(2 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollNoItemsUsesDayStartTime()
    {
        Render([], CalendarView.Day);
        LastScroll().Should().Be(8 * PixelsPerHour); // DayStartTime defaults to 08:00
    }

    [Test]
    public void AutoScrollToFirstItemDisabled()
    {
        Render([Item(Wednesday, 10)], CalendarView.Day, autoScroll: false);
        ScrollPositions().Should().Equal(8 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollItemsLoadedAfterFirstRender()
    {
        var cut = Render([], CalendarView.Day);
        LastScroll().Should().Be(8 * PixelsPerHour);

        cut.Render(p => p.Add(x => x.Items, [Item(Wednesday, 10)]));
        LastScroll().Should().Be(10 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollItemsChangedInSameRange()
    {
        var cut = Render([Item(Wednesday, 10)], CalendarView.Day);
        var scrollCount = ScrollPositions().Count;

        // eg, an item is dragged to an earlier time or a new item is added
        cut.Render(p => p.Add(x => x.Items, [Item(Wednesday, 7), Item(Wednesday, 10)]));
        ScrollPositions().Count.Should().Be(scrollCount);
    }

    [Test]
    public void AutoScrollNavigateToNextWeek()
    {
        var nextWeek = Wednesday.AddDays(7);
        var cut = Render([Item(Wednesday, 10), Item(nextWeek, 7)]);
        LastScroll().Should().Be(10 * PixelsPerHour);

        cut.FindAll("button.mud-icon-button")[1].Click();
        LastScroll().Should().Be(7 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollMonthToWeekView()
    {
        var cut = Render([Item(Wednesday, 10), Item(Wednesday.AddDays(2), 7)], CalendarView.Month);
        ScrollPositions().Should().BeEmpty("month view does not scroll");

        // Toolbar buttons are Month, Week, Work Week, Day
        cut.FindComponent<EnumSwitch<CalendarView>>().FindAll("button")[1].Click();
        LastScroll().Should().Be(7 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollMonthToDayView()
    {
        var cut = Render([Item(Wednesday, 10), Item(Wednesday.AddDays(2), 7)], CalendarView.Month);
        cut.FindComponent<EnumSwitch<CalendarView>>().FindAll("button")[3].Click();
        LastScroll().Should().Be(10 * PixelsPerHour);  // Only the item on the current day counts, not the earlier one on Friday
    }

    [Test]
    public void AutoScrollMonthToWeekViewNoItems()
    {
        var cut = Render([], CalendarView.Month);
        cut.FindComponent<EnumSwitch<CalendarView>>().FindAll("button")[1].Click();
        LastScroll().Should().Be(8 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollWeekToMonthAndBack()
    {
        var cut = Render([Item(Wednesday, 10)], CalendarView.Week);
        var scrollCount = ScrollPositions().Count;

        var buttons = cut.FindComponent<EnumSwitch<CalendarView>>();
        buttons.FindAll("button")[0].Click(); // Month
        buttons.FindAll("button")[1].Click(); // Week

        ScrollPositions().Count.Should().Be(scrollCount + 1);
        LastScroll().Should().Be(10 * PixelsPerHour);
    }

    [Test]
    public void ScrollToTimeAfterViewChange()
    {
        var cut = Render([Item(Wednesday, 10)], CalendarView.Week);
        var calendar = cut.FindComponent<MudCalendar<CalendarItem>>();

        // Switch from week to day view, then scroll
        cut.Render(p => p.Add(x => x.View, CalendarView.Day));
        var scrollCount = ScrollPositions().Count;
        calendar.Instance.ScrollToTime(new TimeOnly(12, 0));

        ScrollPositions().Count.Should().Be(scrollCount + 1);
        LastScroll().Should().Be(12 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollFirstItemPriorityOverCurrentTime()
    {
        Render([Item(Wednesday, 10)], CalendarView.Day, autoScrollToCurrentTime: true);

        ScrollPositions().Should().Equal(10 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollNoItemsUsesCurrentTime()
    {
        var before = DateTime.Now;
        Render([], CalendarView.Day, autoScrollToCurrentTime: true);
        var after = DateTime.Now;

        LastScroll().Should().BeInRange(CurrentTimePixels(before), CurrentTimePixels(after));
    }

    [Test]
    public void AutoScrollCurrentTimeThenItemsLoaded()
    {
        var before = DateTime.Now;
        var cut = Render([], CalendarView.Day, autoScrollToCurrentTime: true);
        var after = DateTime.Now;
        LastScroll().Should().BeInRange(CurrentTimePixels(before), CurrentTimePixels(after));

        cut.Render(p => p.Add(x => x.Items, [Item(Wednesday, 10)]));
        LastScroll().Should().Be(10 * PixelsPerHour);
    }

    [Test]
    public void AutoScrollNavigateToRangeWithoutItems()
    {
        var cut = Render([Item(Wednesday, 10)], autoScrollToCurrentTime: true);
        LastScroll().Should().Be(10 * PixelsPerHour);

        var before = DateTime.Now;
        cut.FindAll("button.mud-icon-button")[1].Click();
        var after = DateTime.Now;

        LastScroll().Should().BeInRange(CurrentTimePixels(before), CurrentTimePixels(after));
    }

    [Test]
    public void AutoScrollToCurrentTimeIgnoresItems()
    {
        var before = DateTime.Now;
        Render([Item(Wednesday, 3)], CalendarView.Day, autoScroll: false, autoScrollToCurrentTime: true);
        var after = DateTime.Now;

        LastScroll().Should().BeInRange(CurrentTimePixels(before), CurrentTimePixels(after));
    }

    private static int CurrentTimePixels(DateTime time)
    {
        return (int)Math.Round((time.Hour * 60 + time.Minute) * PixelsPerHour / 60.0);
    }

    private static CalendarItem Item(DateTime date, double startHour, double? endHour = null, bool allDay = false)
    {
        return new()
        {
            Start = date.AddHours(startHour),
            End = date.AddHours(endHour ?? startHour + 1),
            AllDay = allDay,
            Text = "Item"
        };
    }

    private List<int> ScrollPositions()
    {
        return _module.Invocations["scroll"].Select(i => (int)i.Arguments[1]!).ToList();
    }

    private int LastScroll() => ScrollPositions().Last();

    private IRenderedComponent<CalendarScrollToFirstItemTest> Render(
        List<CalendarItem> items,
        CalendarView view = CalendarView.Week,
        bool autoScroll = true,
        TimeOnly? minVisibleTime = null,
        DateTime? currentDay = null,
        bool autoScrollToCurrentTime = false)
    {
        return Context.Render<CalendarScrollToFirstItemTest>(p => p
            .Add(x => x.Items, items)
            .Add(x => x.View, view)
            .Add(x => x.AutoScroll, autoScroll)
            .Add(x => x.AutoScrollToCurrentTime, autoScrollToCurrentTime)
            .Add(x => x.MinVisibleTime, minVisibleTime)
            .Add(x => x.CurrentDay, currentDay ?? Wednesday));
    }

}
