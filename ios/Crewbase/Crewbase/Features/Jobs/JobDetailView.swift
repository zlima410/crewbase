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

    @Environment(AuthService.self) private var auth

    @State private var job: Job?
    @State private var errorMessage: String?

    var body: some View {
        content
            .navigationTitle(job?.jobNumber ?? "Job")
            .navigationBarTitleDisplayMode(.inline)
            .task { await load() }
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
}
