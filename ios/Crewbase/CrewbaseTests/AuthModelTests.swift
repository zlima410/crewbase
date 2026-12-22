//
//  AuthModelTests.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/20/26.
//
import Foundation
import Testing
@testable import Crewbase

@MainActor
struct AuthModelTests {

    @Test func decodesMeFromTheAPI() throws {
        let json = """
        {
          "userId": "5f0c2a8e-1b6d-4c6e-9a51-3f1f4b2d7c10",
          "companyId": "11111111-1111-1111-1111-111111111111",
          "firstName": "Zack",
          "lastName": "Lima",
          "email": "zack@example.com",
          "role": "Owner",
          "timeZoneId": null
        }
        """

        let me = try JSONDecoder.api.decode(Me.self, from: Data(json.utf8))

        #expect(me.firstName == "Zack")
        #expect(me.role == "Owner")
        #expect(me.timeZoneId == nil)
    }

    @Test func signedInStatesCompareByEmail() {
        #expect(AuthService.State.signedIn(email: "a@x.com") == .signedIn(email: "a@x.com"))
        #expect(AuthService.State.signedIn(email: "a@x.com") != .signedOut)
    }
}
