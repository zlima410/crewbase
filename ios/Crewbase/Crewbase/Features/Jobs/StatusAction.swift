//
//  StatusAction.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/22/26.
//
import Foundation

/// A status change the crew can make from Job Detail.
struct StatusAction: Identifiable, Equatable {
    let target: JobStatus
    let title: String
    let systemImage: String
    /// When set, ask before changing, and show this message. For changes that can't be undone.
    let confirmation: String?

    var id: JobStatus { target }
}

extension StatusAction {
    /// The buttons to offer, given where the job is now and where the API says it may go.
    /// Cancelling is the office's call, so it never shows here.
    static func crewActions(from current: JobStatus, allowed: [JobStatus]) -> [StatusAction] {
        allowed.compactMap { target -> StatusAction? in
            switch (current, target) {
            case (.scheduled, .inProgress):
                return StatusAction(
                    target: target, title: "Start job", systemImage: "play.fill",
                    confirmation: nil)
            case (.waiting, .inProgress):
                return StatusAction(
                    target: target, title: "Resume job", systemImage: "play.fill",
                    confirmation: nil)
            case (_, .waiting):
                return StatusAction(
                    target: target, title: "Mark as waiting", systemImage: "pause.fill",
                    confirmation: nil)
            case (_, .completed):
                return StatusAction(
                    target: target, title: "Complete job", systemImage: "checkmark.circle.fill",
                    confirmation: "This tells the office the work is finished. A completed job can't be reopened.")
            default:
                return nil
            }
        }
    }
}
