//
//  HealthStatus.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/19/26.
//
import Foundation

/// The answer from GET /health.
struct HealthStatus: Decodable {
    let status: String
}
