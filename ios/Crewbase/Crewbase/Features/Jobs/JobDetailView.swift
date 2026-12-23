//
//  JobDetailView.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/22/26.
//
import SwiftUI

/// Everything a crew needs on site for one job, and nothing they don't.
struct JobDetailView: View {
    let jobId: UUID
    /// The company's time zone, passed down from My Jobs.
    let timeZone: TimeZone
    /// Called after the job changes, so the screen we came from can refresh.
    var onJobChanged: () async -> Void = {}

    @Environment(AuthService.self) private var auth

    @State private var job: Job?
    @State private var errorMessage: String?
    @State private var isUpdating = false
    /// The action waiting for "are you sure?", while the dialog is showing.
    @State private var pendingAction: StatusAction?
    /// The last status change that failed, while its alert is showing.
    @State private var statusFailure: StatusFailure?
    /// Goes up by one after each successful change, to trigger the success buzz.
    @State private var successCount = 0

    private struct StatusFailure {
        let message: String
        /// What "Try again" should repeat, or nil when trying again won't help.
        let retry: StatusAction?
    }

    var body: some View {
        content
            .navigationTitle(job?.jobNumber ?? "Job")
            .navigationBarTitleDisplayMode(.inline)
            .task { await load() }
            .sensoryFeedback(.success, trigger: successCount)
            .confirmationDialog(
                pendingAction?.title ?? "",
                isPresented: Binding(
                    get: { pendingAction != nil },
                    set: { isShowing in if !isShowing { pendingAction = nil } }),
                titleVisibility: .visible,
                presenting: pendingAction
            ) { action in
                Button(action.title) { Task { await updateStatus(action) } }
                Button("Not yet", role: .cancel) {}
            } message: { action in
                Text(action.confirmation ?? "")
            }
            .alert(
                "Couldn't update the job",
                isPresented: Binding(
                    get: { statusFailure != nil },
                    set: { isShowing in if !isShowing { statusFailure = nil } }),
                presenting: statusFailure
            ) { failure in
                if let retry = failure.retry {
                    Button("Try again") { Task { await updateStatus(retry) } }
                }
                Button("OK", role: .cancel) {}
            } message: { failure in
                Text(failure.message)
            }
    }

    @ViewBuilder
    private var content: some View {
        if let job {
            List {
                if let errorMessage {
                    Label(errorMessage, systemImage: "exclamationmark.triangle")
                        .foregroundStyle(.orange)
                }
                summarySection(job)
                statusSection(job)
                customerSection(job)
                propertySection(job)
                roomsSection(job)
                notesSections(job)
            }
            .refreshable { await load() }
        } else if let errorMessage {
            ContentUnavailableView {
                Label("Couldn't load this job", systemImage: "exclamationmark.triangle")
            } description: {
                Text(errorMessage)
            } actions: {
                Button("Try again") { Task { await load() } }
            }
        } else {
            ProgressView("Loading job…")
        }
    }

    // MARK: - Sections

    private func summarySection(_ job: Job) -> some View {
        Section {
            HStack {
                Text(job.customerName)
                    .font(.title3.bold())
                Spacer()
                StatusBadge(status: job.status)
            }
            if let start = job.scheduledStart {
                LabeledContent("Starts", value: start.formatted(dateTimeStyle))
            }
            if let end = job.scheduledEnd {
                LabeledContent("Ends", value: end.formatted(dateTimeStyle))
            }
            if let description = job.description {
                Text(description)
            }
        }
    }
    
    @ViewBuilder
    private func statusSection(_ job: Job) -> some View {
        let actions = StatusAction.crewActions(from: job.status, allowed: job.nextStatuses)
        if !actions.isEmpty {
            Section("Update status") {
                ForEach(actions) { action in
                    Button {
                        if action.confirmation != nil {
                            pendingAction = action
                        } else {
                            Task { await updateStatus(action) }
                        }
                    } label: {
                        Label(action.title, systemImage: action.systemImage)
                    }
                    .disabled(isUpdating)
                }
                if isUpdating {
                    ProgressView("Updating…")
                }
            }
        }
    }

    private func customerSection(_ job: Job) -> some View {
        Section("Customer") {
            if let phoneURL = job.phoneURL {
                Link(destination: phoneURL) {
                    Label(job.customerPhone, systemImage: "phone")
                }
            }
            if let email = job.customerEmail, let emailURL = URL(string: "mailto:\(email)") {
                Link(destination: emailURL) {
                    Label(email, systemImage: "envelope")
                }
            }
        }
    }

    private func propertySection(_ job: Job) -> some View {
        Section("Property") {
            if let mapsURL = job.mapsURL {
                Link(destination: mapsURL) {
                    Label(job.propertyAddress, systemImage: "map")
                }
            } else {
                Text(job.propertyAddress)
            }
            if let access = job.propertyAccessNotes {
                LabeledContent("Access") {
                    Text(access)
                }
            }
        }
    }

    private func roomsSection(_ job: Job) -> some View {
        Section {
            ForEach(job.orderedRooms) { room in
                RoomRow(room: room)
            }
        } header: {
            Text("Rooms")
        } footer: {
            Text("\(job.totalSquareFeet.formatted()) sq ft in total")
        }
    }

    @ViewBuilder
    private func notesSections(_ job: Job) -> some View {
        if let notes = job.customerNotes {
            Section("Customer notes") {
                Text(notes)
            }
        }
        if let notes = job.internalNotes {
            Section("Internal notes") {
                Text(notes)
            }
        }
    }

    private var dateTimeStyle: Date.FormatStyle {
        Date.FormatStyle(date: .abbreviated, time: .shortened, timeZone: timeZone)
    }

    // MARK: - Loading

    private func load() async {
        let client = APIClient(accessToken: auth.accessToken)
        do {
            let loaded: Job = try await client.get("/api/v1/jobs/\(jobId)")
            job = loaded
            errorMessage = nil
        } catch APIError.unauthorized {
            await auth.signOut()
        } catch {
            errorMessage = error.localizedDescription
        }
    }
    
    private func updateStatus(_ action: StatusAction) async {
        isUpdating = true
        defer { isUpdating = false }

        let client = APIClient(accessToken: auth.accessToken)
        do {
            let updated: Job = try await client.patch(
                "/api/v1/jobs/\(jobId)/status",
                body: UpdateJobStatusRequest(status: action.target))
            job = updated
            successCount += 1
            await onJobChanged()
        } catch APIError.unauthorized {
            await auth.signOut()
        } catch APIError.server(status: 409, let problem) {
            // Someone else changed the job first. Show them where it is now.
            statusFailure = StatusFailure(
                message: problem?.detail ?? "This job was changed by someone else.",
                retry: nil)
            await load()
        } catch {
            statusFailure = StatusFailure(message: error.localizedDescription, retry: action)
        }
    }
}
