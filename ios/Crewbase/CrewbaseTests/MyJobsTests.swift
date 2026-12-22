//
//  MyJobsTests.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/21/26.
//
import Foundation
import Testing
@testable import Crewbase

@MainActor
struct MyJobsTests {
    private let newYork = TimeZone(identifier: "America/New_York")!

    @Test func decodesAScheduleFromTheAPI() throws {
        let json = """
        {
          "from": "2026-12-22",
          "to": "2027-01-04",
          "timeZoneId": "America/New_York",
          "items": [{
            "id": "5f0c2a8e-1b6d-4c6e-9a51-3f1f4b2d7c10",
            "jobNumber": "JOB-0042",
            "status": "InProgress",
            "customerId": "11111111-1111-1111-1111-111111111111",
            "customerName": "Johnson Residence",
            "propertyAddress": "12 Oak Street",
            "scheduledStart": "2026-12-22T13:00:00.1234567+00:00",
            "scheduledEnd": null,
            "workTypes": ["Refinishing", "ScreenAndRecoat"]
          }]
        }
        """

        let schedule = try JSONDecoder.api.decode(ScheduleResponse.self, from: Data(json.utf8))
        let job = try #require(schedule.items.first)

        #expect(schedule.timeZoneId == "America/New_York")
        #expect(job.status == .inProgress)
        #expect(job.workTypes == [.refinishing, .screenAndRecoat])
        #expect(job.scheduledEnd == nil)
    }

    @Test func apiDayUsesTheGivenTimeZone() throws {
        // 03:30 UTC on Dec 23 is still the evening of Dec 22 in New York.
        let lateEvening = try date("2026-12-23T03:30:00Z")

        #expect(APIDay.string(from: lateEvening, in: newYork) == "2026-12-22")
        #expect(APIDay.string(from: lateEvening, in: .gmt) == "2026-12-23")
    }

    @Test func groupsByDayAndKeepsOngoingJobsUnderToday() throws {
        let now = try date("2026-12-22T15:00:00Z")                  // 10 AM in New York
        let ongoing = try job(starting: "2026-12-21T14:00:00Z")     // started yesterday
        let afternoon = try job(starting: "2026-12-22T18:30:00Z")   // today, 1:30 PM
        let morning = try job(starting: "2026-12-22T13:00:00Z")     // today, 8:00 AM
        let tomorrow = try job(starting: "2026-12-23T14:00:00Z")

        let days = JobDay.group([afternoon, tomorrow, ongoing, morning], in: newYork, now: now)

        #expect(days.count == 2)
        #expect(days[0].title(in: newYork, now: now) == "Today")
        #expect(days[0].jobs.map(\.id) == [ongoing.id, morning.id, afternoon.id])
        #expect(days[1].title(in: newYork, now: now) == "Tomorrow")
        #expect(days[1].jobs.map(\.id) == [tomorrow.id])
    }

    private func date(_ iso: String) throws -> Date {
        try #require(ISO8601DateFormatter().date(from: iso))
    }

    private func job(starting iso: String) throws -> ScheduleItem {
        ScheduleItem(
            id: UUID(), jobNumber: "JOB-0001", status: .scheduled,
            customerId: UUID(), customerName: "Test Customer",
            propertyAddress: "1 Main Street",
            scheduledStart: try date(iso), scheduledEnd: nil,
            workTypes: [.repair])
    }
}
