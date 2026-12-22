//
//  JobRow.swift
//  Crewbase
//
//  Created by Zachary Lima on 12/21/26.
//
import SwiftUI

/// One job in the My Jobs list: when, who, what and where.
struct JobRow: View {
    let job: ScheduleItem
    let timeZone: TimeZone

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(job.scheduledStart,
                     format: Date.FormatStyle(date: .omitted, time: .shortened, timeZone: timeZone))
                    .font(.headline)
                Spacer()
                StatusBadge(status: job.status)
            }
            Text(job.customerName)
            if !job.workTypes.isEmpty {
                Text(job.workTypes.map(\.label).formatted(.list(type: .and)))
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
            }
            Text(job.propertyAddress)
                .font(.footnote)
                .foregroundStyle(.secondary)
                .lineLimit(1)
        }
        .padding(.vertical, 2)
    }
}

/// A small coloured capsule with the status name.
struct StatusBadge: View {
    let status: JobStatus

    var body: some View {
        Text(status.label)
            .font(.caption.bold())
            .padding(.horizontal, 8)
            .padding(.vertical, 2)
            .foregroundStyle(status.color)
            .background(status.color.opacity(0.15), in: Capsule())
    }
}

extension JobStatus {
    /// Lives here, not in Models/, so the models never need SwiftUI.
    var color: Color {
        switch self {
        case .scheduled: .blue
        case .inProgress: .orange
        case .waiting: .yellow
        case .completed: .green
        case .cancelled: .gray
        }
    }
}

#if DEBUG
extension ScheduleItem {
    /// Sample data for previews.
    static let preview = ScheduleItem(
        id: UUID(), jobNumber: "JOB-0042", status: .inProgress,
        customerId: UUID(), customerName: "Johnson Residence",
        propertyAddress: "12 Oak Street, Springfield",
        scheduledStart: .now, scheduledEnd: nil,
        workTypes: [.refinishing, .screenAndRecoat])
}
#endif

#Preview {
    List {
        JobRow(job: .preview, timeZone: .current)
    }
}
