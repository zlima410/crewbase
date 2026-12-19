//
//  ProblemDetails.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/19/26.
//
import Foundation

/// The error the API sends
struct ProblemDetails: Decodable {
    let title: String?
    let detail: String?
    let status: Int?
    
    /// Field-by-field messages on a 400 validation error, e.g. ["Text": ["The Text field is required."]].
    let errors: [String: [String]]?
}
