//
//  JobStatus.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/21/26.
//
import Foundation

/// Where a job is in its life. The raw values match the API's JSON exactly.
enum JobStatus: String, Codable, CaseIterable {
    case scheduled = "Scheduled"
    case inProgress = "InProgress"
    case waiting = "Waiting"
    case completed = "Completed"
    case cancelled = "Cancelled"

    /// What a person reads on screen.
    var label: String {
        switch self {
        case .scheduled: "Scheduled"
        case .inProgress: "In progress"
        case .waiting: "Waiting"
        case .completed: "Completed"
        case .cancelled: "Cancelled"
        }
    }
}
