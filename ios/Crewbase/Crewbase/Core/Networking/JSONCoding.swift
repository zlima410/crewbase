//
//  JSONCoding.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/19/26.
//
import Foundation

extension JSONDecoder {
    /// Decodes the API's JSON, including its .NET-style dates.
    static let api: JSONDecoder = {
        let decoder = JSONDecoder()
        decoder.dateDecodingStrategy = .custom { decoder in
            let container = try decoder.singleValueContainer()
            let text = try container.decode(String.self)
            guard let date = APIDate.parse(text) else {
                throw DecodingError.dataCorruptedError(in: container, debugDescription: "Not an ISO 8601 date: \(text)")
            }
            return date
        }
        return decoder
    }()
}

extension JSONEncoder {
    /// Encodes request bodies the way the API expects.
    static let api: JSONEncoder = {
        let encoder = JSONEncoder()
        encoder.dateEncodingStrategy = .iso8601
        return encoder
    }()
}

nonisolated enum APIDate {
    /// Parses "2026-12-19T05:13:08.1234567+00:00" (any number of fraction digits, or none).
    static func parse(_ text: String) -> Date? {
        let formatter = ISO8601DateFormatter()

        guard let dot = text.firstIndex(of: ".") else {
            formatter.formatOptions = [.withInternetDateTime]
            return formatter.date(from: text)
        }

        let digitsStart = text.index(after: dot)
        let digitsEnd = text[digitsStart...].firstIndex(where: { !$0.isNumber }) ?? text.endIndex
        let millis = String(text[digitsStart..<digitsEnd].prefix(3))
            .padding(toLength: 3, withPad: "0", startingAt: 0)
        let trimmed = String(text[..<dot]) + "." + millis + String(text[digitsEnd...])

        formatter.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        return formatter.date(from: trimmed)
    }
}
