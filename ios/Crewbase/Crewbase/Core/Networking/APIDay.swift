//
//  APIDay.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/21/26.
//
import Foundation

/// Calendar days the way the API's DateOnly values want them: "2026-12-22".
enum APIDay {
    static func string(from date: Date, in timeZone: TimeZone = .current) -> String {
        date.formatted(Date.ISO8601FormatStyle(timeZone: timeZone).year().month().day())
    }
}
