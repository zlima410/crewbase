//
//  NetworkingTests.swift
//  CrewbaseTests
//
//  Created by Zachary Lima on 12/19/26.
//
import Foundation
import Testing
@testable import Crewbase

@MainActor
struct NetworkingTests {

    @Test func parsesDatesTheWayDotNetWritesThem() {
        #expect(APIDate.parse("2026-12-19T05:13:08.1234567+00:00") != nil)
        #expect(APIDate.parse("2026-12-19T05:13:08.5Z") != nil)
        #expect(APIDate.parse("2026-12-19T05:13:08+00:00") != nil)
        #expect(APIDate.parse("not a date") == nil)
    }

    @Test func buildsAnAuthorizedRequest() async {
        let client = APIClient(
            baseURL: URL(string: "http://localhost:5148")!,
            accessToken: { "test-token" })

        let request = await client.makeRequest(
            "GET", "/api/v1/jobs", query: [URLQueryItem(name: "page", value: "1")])

        #expect(request.url?.absoluteString == "http://localhost:5148/api/v1/jobs?page=1")
        #expect(request.httpMethod == "GET")
        #expect(request.value(forHTTPHeaderField: "Authorization") == "Bearer test-token")
    }

    @Test func leavesOutAuthorizationWhenSignedOut() async {
        let client = APIClient(baseURL: URL(string: "http://localhost:5148")!)

        let request = await client.makeRequest("GET", "/health")

        #expect(request.value(forHTTPHeaderField: "Authorization") == nil)
    }

    @Test func showsTheServersExplanation() {
        let problem = ProblemDetails(
            title: "Job status cannot change.",
            detail: "A Completed job cannot move to InProgress.",
            status: 409,
            errors: nil)

        let error = APIError.server(status: 409, problem: problem)

        #expect(error.errorDescription == "A Completed job cannot move to InProgress.")
    }
}
