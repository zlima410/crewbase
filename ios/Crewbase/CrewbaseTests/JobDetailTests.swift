//
//  JobDetailTests.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/22/26.
//
import Foundation
import Testing
@testable import Crewbase

@MainActor
struct JobDetailTests {

    @Test func decodesAJobFromTheAPI() throws {
        let job = try makeJob()

        #expect(job.jobNumber == "JOB-0042")
        #expect(job.status == .scheduled)
        #expect(job.nextStatuses == [.inProgress, .cancelled])
        #expect(job.customerEmail == nil)
        #expect(job.orderedRooms.map(\.name) == ["Living room", "Hallway"])
        #expect(job.orderedRooms[0].installationMethod == .nailDown)
        #expect(job.orderedRooms[1].finishType == nil)
        #expect(job.totalSquareFeet == 370.75)
    }

    @Test func phoneLinkKeepsOnlyDigits() throws {
        let job = try makeJob(phone: "(555) 123-4567")

        #expect(job.phoneURL?.absoluteString == "tel:5551234567")
    }

    @Test func noPhoneLinkWithoutDigits() throws {
        let job = try makeJob(phone: "n/a")

        #expect(job.phoneURL == nil)
    }

    @Test func mapsLinkCarriesTheWholeAddress() throws {
        let job = try makeJob()
        let url = try #require(job.mapsURL)
        let query = URLComponents(url: url, resolvingAgainstBaseURL: false)?.queryItems?.first

        #expect(url.host() == "maps.apple.com")
        #expect(query?.value == "12 Oak Street, Springfield, IL 62701")
    }

    /// A job as the API sends it, including fields the app ignores.
    private func makeJob(phone: String = "555-0100") throws -> Job {
        let json = """
        {
          "id": "5f0c2a8e-1b6d-4c6e-9a51-3f1f4b2d7c10",
          "jobNumber": "JOB-0042",
          "status": "Scheduled",
          "estimateId": "22222222-2222-2222-2222-222222222222",
          "customerName": "Johnson Residence",
          "customerPhone": "\(phone)",
          "customerEmail": null,
          "propertyAddress": "12 Oak Street, Springfield, IL 62701",
          "propertyAccessNotes": "Key in the lockbox",
          "description": null,
          "internalNotes": null,
          "customerNotes": null,
          "scheduledStart": "2026-12-22T13:00:00+00:00",
          "scheduledEnd": null,
          "rooms": [
            {
              "id": "33333333-3333-3333-3333-333333333333",
              "name": "Hallway",
              "squareFeet": 120.25,
              "flooringType": "ExistingHardwood",
              "workType": "Refinishing",
              "installationMethod": "Existing",
              "finishType": null,
              "notes": null,
              "position": 1
            },
            {
              "id": "44444444-4444-4444-4444-444444444444",
              "name": "Living room",
              "squareFeet": 250.5,
              "flooringType": "SolidHardwood",
              "workType": "NewInstallation",
              "installationMethod": "NailDown",
              "finishType": "WaterBased",
              "notes": "Match the dining room stain",
              "position": 0
            }
          ],
          "nextStatuses": ["InProgress", "Cancelled"]
        }
        """
        return try JSONDecoder.api.decode(Job.self, from: Data(json.utf8))
    }
}
