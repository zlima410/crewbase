//
//  WorkType.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/21/26.
//
import Foundation

/// The kinds of flooring work a job can include. Raw values match the API.
enum WorkType: String, Codable, CaseIterable {
    case newInstallation = "NewInstallation"
    case refinishing = "Refinishing"
    case repair = "Repair"
    case screenAndRecoat = "ScreenAndRecoat"
    case removal = "Removal"

    var label: String {
        switch self {
        case .newInstallation: "New installation"
        case .refinishing: "Refinishing"
        case .repair: "Repair"
        case .screenAndRecoat: "Screen and recoat"
        case .removal: "Removal"
        }
    }
}
