//
//  MyJobsView.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/21/26.
//
import SwiftUI

/// The crew's home screen: today's and upcoming jobs, grouped by day.
struct MyJobsView: View {
    @Environment(AuthService.self) private var auth

    @State private var days: [JobDay] = []
    @State private var timeZone: TimeZone = .current
    @State private var hasLoaded = false
    @State private var errorMessage: String?

    /// How far ahead "upcoming" reaches. The API allows up to 42 days.
    private let daysAhead = 14

    var body: some View {
        NavigationStack {
            content
                .navigationTitle("My Jobs")
                .navigationDestination(for: ScheduleItem.self) { job in
                    JobDetailView(jobId: job.id, timeZone: timeZone) {
                        await load()
                    }
                }
                .toolbar {
                    ToolbarItem(placement: .topBarTrailing) {
                        Menu {
                            Button("Sign out", role: .destructive) {
                                Task { await auth.signOut() }
                            }
                        } label: {
                            Image(systemName: "person.crop.circle")
                        }
                    }
                }
        }
        .task { await load() }
    }

    @ViewBuilder
    private var content: some View {
        if !hasLoaded {
            ProgressView("Loading jobs…")
        } else if days.isEmpty, let errorMessage {
            ContentUnavailableView {
                Label("Couldn't load jobs", systemImage: "exclamationmark.triangle")
            } description: {
                Text(errorMessage)
            } actions: {
                Button("Try again") { Task { await load() } }
            }
        } else if days.isEmpty {
            ContentUnavailableView {
                Label("No upcoming jobs", systemImage: "calendar")
            } description: {
                Text("Jobs scheduled for the next two weeks show up here.")
            } actions: {
                Button("Refresh") { Task { await load() } }
            }
        } else {
            List {
                if let errorMessage {
                    Label(errorMessage, systemImage: "exclamationmark.triangle")
                        .foregroundStyle(.orange)
                }
                ForEach(days) { day in
                    Section(day.title(in: timeZone)) {
                        ForEach(day.jobs) { job in
                            NavigationLink(value: job) {
                                JobRow(job: job, timeZone: timeZone)
                            }
                        }
                    }
                }
            }
            .refreshable { await load() }
        }
    }

    private func load() async {
        let client = APIClient(accessToken: auth.accessToken)
        let from = Date.now
        let to = Calendar.current.date(byAdding: .day, value: daysAhead - 1, to: from) ?? from

        do {
            let schedule: ScheduleResponse = try await client.get(
                "/api/v1/schedule",
                query: [
                    URLQueryItem(name: "from", value: APIDay.string(from: from)),
                    URLQueryItem(name: "to", value: APIDay.string(from: to)),
                ])
            let zone = TimeZone(identifier: schedule.timeZoneId) ?? .current
            timeZone = zone
            days = JobDay.group(schedule.items, in: zone)
            errorMessage = nil
        } catch APIError.unauthorized {
            await auth.signOut()
        } catch {
            errorMessage = error.localizedDescription
        }
        hasLoaded = true
    }
}

#Preview {
    MyJobsView()
        .environment(AuthService())
}
