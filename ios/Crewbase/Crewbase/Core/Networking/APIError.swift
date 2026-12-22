//
//  APIError.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/19/26.
//
import Foundation

/// Everything that can go wrong talking to the Crewbase API, as something the UI can show.
enum APIError: Error, LocalizedError {
    /// No connection, a timeout, or the server couldn't be reached.
    case network(URLError)
    /// The token is missing, expired or rejected (401).
    case unauthorized
    /// The server answered with an error status, usually with a Problem Details body.
    case server(status: Int, problem: ProblemDetails?)
    /// The server answered 2xx but the JSON didn't match our model.
    case decoding(Error)
    
    var errorDescription: String? {
        switch self {
        case .network(let error):
            return error.code == .notConnectedToInternet ? "You're offline. Check your connection and try again." : "Couldn't reach server. Try again in a moment."
        case .unauthorized:
            return "Your session has expired. Please sign in again."
        case .server(let status, let problem):
            if let detail = problem?.detail, !detail.isEmpty { return detail }
            if let title = problem?.title, !title.isEmpty { return title }
            if status == 429 { return "Too many requests. Please wait a moment and try again." }
            return status >= 500 ? "Something went wrong on our end. Please try again." : "Request failed (\(status))."
        case .decoding:
            return "The app couldn't read the server's response. It may need an update."
        }
    }
}
