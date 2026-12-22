//
//  Me.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/20/26.
//
import Foundation

/// The signed-in user, from GET /api/v1/me.
struct Me: Decodable {
    let userId: UUID
    let companyId: UUID
    let firstName: String
    let lastName: String
    let email: String
    let role: String
    /// The company's IANA time zone, such as "America/New_York". Nil until it's set.
    let timeZoneId: String?
}
