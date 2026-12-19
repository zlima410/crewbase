//
//  ContentView.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/19/26.
//

import SwiftUI

struct ContentView: View {
    private let environment = AppEnvironment.current

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Crewbase")
                .font(.largeTitle.bold())
            LabeledContent("API", value: environment.apiBaseURL.absoluteString)
            LabeledContent("Supabase", value: environment.supabaseURL.host() ?? "unknown")
            LabeledContent("Anon key", value: environment.supabaseAnonKey.isEmpty ? "missing" : "set")
        }
        .padding()
    }
}

#Preview {
    ContentView()
}
