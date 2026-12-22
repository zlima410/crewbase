//
//  ContentView.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/19/26.
//
import SwiftUI

struct ContentView: View {
    @Environment(AuthService.self) private var auth

    @State private var greeting = "Not checked yet"
    @State private var isChecking = false

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Crewbase")
                .font(.largeTitle.bold())
            LabeledContent("API", value: AppEnvironment.current.apiBaseURL.absoluteString)
            LabeledContent("You", value: greeting)

            Button("Who am I?") {
                Task { await loadMe() }
            }
            .buttonStyle(.borderedProminent)
            .disabled(isChecking)

            Button("Sign out", role: .destructive) {
                Task { await auth.signOut() }
            }
        }
        .padding()
    }

    private func loadMe() async {
        isChecking = true
        defer { isChecking = false }

        let client = APIClient(accessToken: auth.accessToken)
        do {
            let me: Me = try await client.get("/api/v1/me")
            greeting = "\(me.firstName) \(me.lastName) (\(me.role))"
        } catch {
            greeting = error.localizedDescription
        }
    }
}

#Preview {
    ContentView()
        .environment(AuthService())
}
