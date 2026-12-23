//
//  RoomRow.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/22/26.
//
import SwiftUI

/// One room on Job Detail: name, size, and what's being done to the floor.
struct RoomRow: View {
    let room: JobRoom

    /// Install method and finish, when the estimate recorded them.
    private var details: [String] {
        [room.installationMethod?.label, room.finishType?.label].compactMap { $0 }
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack(alignment: .firstTextBaseline) {
                Text(room.name)
                    .font(.headline)
                Spacer()
                Text("\(room.squareFeet.formatted()) sq ft")
                    .monospacedDigit()
            }
            Text("\(room.workType.label) · \(room.flooringType.label)")
                .font(.subheadline)
            if !details.isEmpty {
                Text(details.joined(separator: " · "))
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
            }
            if let notes = room.notes {
                Text(notes)
                    .font(.footnote)
                    .foregroundStyle(.secondary)
            }
        }
        .padding(.vertical, 2)
    }
}
