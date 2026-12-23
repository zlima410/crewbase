//
//  StatusActionTests.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/22/26.
//
import Foundation
import Testing
@testable import Crewbase

@MainActor
struct StatusActionTests {

    @Test func scheduledJobCanBeStartedButNotCancelled() {
        let actions = StatusAction.crewActions(from: .scheduled, allowed: [.inProgress, .cancelled])

        #expect(actions.map(\.title) == ["Start job"])
    }

    @Test func jobInProgressCanWaitOrComplete() {
        let actions = StatusAction.crewActions(
            from: .inProgress, allowed: [.waiting, .completed, .cancelled])

        #expect(actions.map(\.target) == [.waiting, .completed])
        #expect(actions[0].confirmation == nil)
        #expect(actions[1].confirmation != nil)
    }

    @Test func waitingJobResumes() {
        let actions = StatusAction.crewActions(from: .waiting, allowed: [.inProgress, .cancelled])

        #expect(actions.map(\.title) == ["Resume job"])
    }

    @Test func completedJobHasNoButtons() {
        #expect(StatusAction.crewActions(from: .completed, allowed: []).isEmpty)
    }

    @Test func statusRequestUsesTheAPIName() throws {
        let data = try JSONEncoder.api.encode(UpdateJobStatusRequest(status: .inProgress))

        #expect(String(decoding: data, as: UTF8.self) == #"{"status":"InProgress"}"#)
    }
}
