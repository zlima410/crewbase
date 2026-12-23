//
//  Job.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/22/26.
//
import Foundation

/// One job, from GET /api/v1/jobs/{id}. Only the fields the crew needs on site.
struct Job: Decodable, Identifiable {
    let id: UUID
    let jobNumber: String
    let status: JobStatus
    let customerName: String
    let customerPhone: String
    let customerEmail: String?
    let propertyAddress: String
    let propertyAccessNotes: String?
    let description: String?
    let internalNotes: String?
    let customerNotes: String?
    let scheduledStart: Date?
    let scheduledEnd: Date?
    let rooms: [JobRoom]
    /// Where this job may move next. Step 30 turns these into buttons.
    let nextStatuses: [JobStatus]
}

/// One room of a job.
struct JobRoom: Decodable, Identifiable {
    let id: UUID
    let name: String
    let squareFeet: Decimal
    let flooringType: FlooringType
    let workType: WorkType
    let installationMethod: InstallationMethod?
    let finishType: FinishType?
    let notes: String?
    let position: Int
}

/// The body of PATCH /api/v1/jobs/{id}/status.
struct UpdateJobStatusRequest: Encodable {
    let status: JobStatus
}

extension Job {
    /// Rooms in the order the estimator listed them.
    var orderedRooms: [JobRoom] {
        rooms.sorted { $0.position < $1.position }
    }

    var totalSquareFeet: Decimal {
        rooms.reduce(0) { total, room in total + room.squareFeet }
    }

    /// A link that starts a phone call, or nil if the number has no digits.
    var phoneURL: URL? {
        let digits = customerPhone.filter { $0.isNumber || $0 == "+" }
        return digits.isEmpty ? nil : URL(string: "tel:\(digits)")
    }

    /// A link that opens the address in Apple Maps.
    var mapsURL: URL? {
        var components = URLComponents(string: "https://maps.apple.com/")
        components?.queryItems = [URLQueryItem(name: "q", value: propertyAddress)]
        return components?.url
    }
}
