//
//  AppEnvironment.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/19/26.
//
import Foundation

/// Settings that differ between Development and Demo builds.
/// Values come from the .xcconfig files, through Info.plist.
struct AppEnvironment {
    let apiBaseURL: URL
    let supabaseURL: URL
    let supabaseAnonKey: String
    
    /// The one shared instance, created the first time anything uses it.
    static let current = AppEnvironment()
    
    private init() {
        apiBaseURL = Self.url(for: "APIBaseURL")
        supabaseURL = Self.url(for: "SupabaseURL")
        supabaseAnonKey = Self.string(for: "SupabaseAnonKey")
    }

    private static func string(for key: String) -> String {
        guard let value = Bundle.main.object(forInfoDictionaryKey: key) as? String,
                !value.isEmpty else {
            fatalError("Missing \(key) in Info.plist. Check the .xcconfig files.")
        }
        return value
    }

    private static func url(for key: String) -> URL {
        let text = string(for: key)
        guard let url = URL(string: text) else {
            fatalError("\(key) is not a valid URL: \(text)")
        }
        return url
    }
}
