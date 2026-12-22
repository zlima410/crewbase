//
//  CrewbaseApp.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/19/26.
//
import SwiftUI

@main
struct CrewbaseApp: App {
    @State private var auth = AuthService()

    var body: some Scene {
        WindowGroup {
            RootView()
                .environment(auth)
                .task { await auth.start() }
        }
    }
}
