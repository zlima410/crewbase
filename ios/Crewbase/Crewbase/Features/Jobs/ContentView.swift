//
//  ContentView.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/19/26.
//
import SwiftUI

struct ContentView: View {
    private let environment = AppEnvironment.current
    private let client = APIClient()

    @State private var apiStatus = "Not checked yet"
    @State private var isChecking = false

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Crewbase")
                .font(.largeTitle.bold())
            LabeledContent("API", value: environment.apiBaseURL.absoluteString)
            LabeledContent("API status", value: apiStatus)

            Button("Check API") {
                Task { await checkAPI() }
            }
            .buttonStyle(.borderedProminent)
            .disabled(isChecking)
        }
        .padding()
    }

    private func checkAPI() async {
        isChecking = true
        defer { isChecking = false }

        do {
            let health: HealthStatus = try await client.get("/health")
            apiStatus = health.status
        } catch {
            apiStatus = error.localizedDescription
        }
    }
}

#Preview {
    ContentView()
}
