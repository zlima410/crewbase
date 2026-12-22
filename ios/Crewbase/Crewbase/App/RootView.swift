//
//  RootView.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/20/26.
//
import SwiftUI

/// Shows the login screen or the app, depending on who's signed in.
struct RootView: View {
    @Environment(AuthService.self) private var auth

    var body: some View {
        switch auth.state {
        case .loading:
            ProgressView()
        case .signedOut:
            LoginView()
        case .signedIn:
            ContentView()
        }
    }
}
