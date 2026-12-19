//
//  APIClient.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/19/26.
//
import Foundation

/// Sends requests to the Crewbase API and turns the answers into Swift values or APIError.
final class APIClient {
    private let baseURL: URL
    private let session: URLSession
    /// Returns the signed-in user's access token, or nil when signed out.
    /// Step 27 plugs Supabase in here; until then there is no token.
    private let accessToken: () async -> String?

    init(
        baseURL: URL = AppEnvironment.current.apiBaseURL,
        session: URLSession = .shared,
        accessToken: @escaping () async -> String? = { nil }
    ) {
        self.baseURL = baseURL
        self.session = session
        self.accessToken = accessToken
    }

    // MARK: - Verbs

    func get<Response: Decodable>(_ path: String, query: [URLQueryItem] = []) async throws -> Response {
        let request = await makeRequest("GET", path, query: query)
        return try await send(request)
    }

    func post<Body: Encodable, Response: Decodable>(_ path: String, body: Body) async throws -> Response {
        let request = await makeRequest("POST", path, body: try JSONEncoder.api.encode(body))
        return try await send(request)
    }

    func patch<Body: Encodable, Response: Decodable>(_ path: String, body: Body) async throws -> Response {
        let request = await makeRequest("PATCH", path, body: try JSONEncoder.api.encode(body))
        return try await send(request)
    }

    // MARK: - Building and sending

    /// Not private, so the tests can check the URL and headers without a network.
    func makeRequest(
        _ method: String, _ path: String, query: [URLQueryItem] = [], body: Data? = nil
    ) async -> URLRequest {
        var url = baseURL.appending(path: path)
        if !query.isEmpty {
            url.append(queryItems: query)
        }

        var request = URLRequest(url: url)
        request.httpMethod = method
        request.setValue("application/json", forHTTPHeaderField: "Accept")

        if let body {
            request.httpBody = body
            request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        }

        if let token = await accessToken() {
            request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
        }

        return request
    }

    private func send<Response: Decodable>(_ request: URLRequest) async throws -> Response {
        let (data, response) = try await load(request)

        guard let http = response as? HTTPURLResponse else {
            throw APIError.server(status: 0, problem: nil)
        }

        switch http.statusCode {
        case 200..<300:
            do {
                return try JSONDecoder.api.decode(Response.self, from: data)
            } catch {
                throw APIError.decoding(error)
            }
        case 401:
            throw APIError.unauthorized
        default:
            let problem = try? JSONDecoder.api.decode(ProblemDetails.self, from: data)
            throw APIError.server(status: http.statusCode, problem: problem)
        }
    }

    /// Does the actual network call, turning connection failures into APIError.network.
    private func load(_ request: URLRequest) async throws -> (Data, URLResponse) {
        do {
            return try await session.data(for: request)
        } catch let error as URLError {
            throw APIError.network(error)
        }
    }
}
