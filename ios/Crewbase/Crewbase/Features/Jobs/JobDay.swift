//
//  JobDay.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/21/26.
//
import Foundation

/// One section of My Jobs: a day in the company's time zone and the jobs on it.
struct JobDay: Identifiable, Hashable {
    /// Midnight at the start of this day, in the company's time zone.
    let date: Date
    let jobs: [ScheduleItem]

    var id: Date { date }
}

extension JobDay {
    /// Groups jobs by the day they start. A job that started on an earlier day and is
    /// still on the schedule goes under today, since that's when the crew is working it.
    static func group(_ items: [ScheduleItem], in timeZone: TimeZone, now: Date = .now) -> [JobDay] {
        let calendar = Calendar.company(timeZone)
        let today = calendar.startOfDay(for: now)

        let byDay = Dictionary(grouping: items) { item in
            max(calendar.startOfDay(for: item.scheduledStart), today)
        }

        return byDay
            .map { day, jobs in
                JobDay(date: day, jobs: jobs.sorted { $0.scheduledStart < $1.scheduledStart })
            }
            .sorted { $0.date < $1.date }
    }

    /// "Today", "Tomorrow", or a date such as "Wednesday, Dec 24".
    func title(in timeZone: TimeZone, now: Date = .now) -> String {
        let calendar = Calendar.company(timeZone)
        if calendar.isDate(date, inSameDayAs: now) { return "Today" }
        if let tomorrow = calendar.date(byAdding: .day, value: 1, to: now),
           calendar.isDate(date, inSameDayAs: tomorrow) {
            return "Tomorrow"
        }

        var style = Date.FormatStyle.dateTime.weekday(.wide).month(.abbreviated).day()
        style.timeZone = timeZone
        return date.formatted(style)
    }
}

extension Calendar {
    /// A Gregorian calendar that works out days in `timeZone` instead of the phone's zone.
    static func company(_ timeZone: TimeZone) -> Calendar {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = timeZone
        return calendar
    }
}
