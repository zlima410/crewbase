//
//  ScheduleItem.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/21/26.
//
import Foundation

/// One job on the schedule, from GET /api/v1/schedule.
struct ScheduleItem: Decodable, Identifiable, Hashable {
    let id: UUID
    let jobNumber: String
    let status: JobStatus
    let customerId: UUID
    let customerName: String
    let propertyAddress: String
    let scheduledStart: Date
    let scheduledEnd: Date?
    let workTypes: [WorkType]
}

/// The whole response. We skip `from` and `to`: we sent them, so we already know them.
struct ScheduleResponse: Decodable {
    /// The company's IANA time zone, such as "America/New_York".
    let timeZoneId: String
    let items: [ScheduleItem]
}
