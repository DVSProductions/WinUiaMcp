using System;
using Avalonia.Controls;

namespace UiaFixture
{
    /// <summary>
    /// A date/time picker of the contract: Avalonia's CalendarDatePicker (a text field with a calendar
    /// drop-down) in the given format. A format without the time of day keeps the time of its value when the
    /// date changes, as a WinForms DateTimePicker does.
    /// </summary>
    internal sealed class DateTimeField : CalendarDatePicker
    {
        private readonly bool _formatHasTime;
        private DateTime _value;

        protected override Type StyleKeyOverride => typeof(CalendarDatePicker);

        public DateTimeField(DateTime value, string? customFormat = null, CalendarDatePickerFormat format = CalendarDatePickerFormat.Custom)
        {
            _value = value;
            _formatHasTime = customFormat != null && customFormat.Contains('H');
            SelectedDateFormat = format;
            if (customFormat != null) CustomDateFormatString = customFormat;
            SelectedDate = value;
            SelectedDateChanged += (s, e) =>
            {
                if (SelectedDate is not { } d) return;
                var next = _formatHasTime ? d : d.Date + _value.TimeOfDay;
                if (next == _value) return;
                _value = next;
                ValueChanged?.Invoke(_value);
            };
        }

        public DateTime Value => _value;

        public event Action<DateTime>? ValueChanged;
    }
}
