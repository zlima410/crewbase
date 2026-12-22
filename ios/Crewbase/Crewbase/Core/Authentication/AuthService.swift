//
//  AuthService.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/20/26.
//
import Foundation
import Observation
import Supabase

/// Owns sign-in for the whole app. Views read `state`; APIClient asks for `accessToken()`.
@Observable
final class AuthService {
    enum State: Equatable {
        /// Checking the Keychain for a saved session, right after launch.
        case loading
        case signedOut
        case signedIn(email: String)
    }
    
    private(set) var state: State = .loading
    
    private let supabase: SupabaseClient
    
    init (environment: AppEnvironment = .current) {
        supabase = SupabaseClient(
            supabaseURL: environment.supabaseURL,
            supabaseKey: environment.supabaseAnonKey,
            options: SupabaseClientOptions(auth: .init(emitLocalSessionAsInitialSession: true)))
    }
    
    /// Follows sign-in, sign-out and token refreshes for as long as the app runs.
    /// The first event says whether a session was saved from last time.
    func start() async {
        for await (event, session) in supabase.auth.authStateChanges {
            switch event {
            case .initialSession, .signedIn, .tokenRefreshed, .userUpdated:
                if let session {
                    state = .signedIn(email: session.user.email ?? "")
                } else {
                    state = .signedOut
                }
            case .signedOut:
                state = .signedOut
            default:
                break
            }
        }
    }
    
    func signIn(email: String, password: String) async throws {
        try await supabase.auth.signIn(email: email, password: password)
    }
    
    func signOut() async {
        do {
            try await supabase.auth.signOut()
        } catch {
            // Offline: at least forget the session on this phone.
            try? await supabase.auth.signOut(scope: .local)
        }
        state = .signedOut
    }
    
    /// A valid access token, refreshed first if it has expired, or nil when signed out.
    func accessToken() async -> String? {
        try? await supabase.auth.session.accessToken
    }
}
