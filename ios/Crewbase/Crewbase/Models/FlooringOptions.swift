//
//  FlooringOptions.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/22/26.
//
import Foundation

/// What the floor is made of. Raw values match the API.
enum FlooringType: String, Codable, CaseIterable {
    case solidHardwood = "SolidHardwood"
    case engineeredHardwood = "EngineeredHardwood"
    case existingHardwood = "ExistingHardwood"
    case other = "Other"

    var label: String {
        switch self {
        case .solidHardwood: "Solid hardwood"
        case .engineeredHardwood: "Engineered hardwood"
        case .existingHardwood: "Existing hardwood"
        case .other: "Other flooring"
        }
    }
}

/// How the floor is (or will be) fixed down.
enum InstallationMethod: String, Codable, CaseIterable {
    case nailDown = "NailDown"
    case glueDown = "GlueDown"
    case floating = "Floating"
    case existing = "Existing"
    case unknown = "Unknown"

    var label: String {
        switch self {
        case .nailDown: "Nail-down"
        case .glueDown: "Glue-down"
        case .floating: "Floating"
        case .existing: "Already installed"
        case .unknown: "Install method unknown"
        }
    }
}

/// The surface finish.
enum FinishType: String, Codable, CaseIterable {
    case waterBased = "WaterBased"
    case oilBased = "OilBased"
    case unfinished = "Unfinished"
    case preFinished = "PreFinished"
    case other = "Other"

    var label: String {
        switch self {
        case .waterBased: "Water-based finish"
        case .oilBased: "Oil-based finish"
        case .unfinished: "Unfinished"
        case .preFinished: "Prefinished"
        case .other: "Other finish"
        }
    }
}
