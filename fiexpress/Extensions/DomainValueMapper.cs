using System;

namespace fiexpress.Extensions
{
    /// <summary>
    /// Maps domain string values between the physical SQL Server database schema
    /// (which preserves legacy Spanish literals for existing records and constraints)
    /// and the English API/UI layer.
    /// </summary>
    public static class DomainValueMapper
    {
        // Clock entry types (table: fichaje.tipo)
        public const string DbClockIn = "Entrada";
        public const string DbClockOut = "Salida";
        public const string ApiClockIn = "Check-In";
        public const string ApiClockOut = "Check-Out";

        // Daily statistic statuses (table: estadistica.estado_dia)
        public const string DbDayAbsent = "AUSENTE";
        public const string DbDayNonWorking = "NO_LABORAL";
        public const string DbDayMajorDelay = "RETRASO_GRAVE";
        public const string DbDayMinorDelay = "RETRASO_LEVE";
        public const string DbDayHighOvertime = "EXTRA_ALTO";
        public const string DbDayNormalOvertime = "EXTRA_NORMAL";
        public const string DbDayNormal = "NORMAL";

        public const string ApiDayAbsent = "ABSENT";
        public const string ApiDayNonWorking = "NON_WORKING";
        public const string ApiDayMajorDelay = "MAJOR_DELAY";
        public const string ApiDayMinorDelay = "MINOR_DELAY";
        public const string ApiDayHighOvertime = "HIGH_OVERTIME";
        public const string ApiDayNormalOvertime = "NORMAL_OVERTIME";
        public const string ApiDayNormal = "NORMAL";

        // Leave request statuses (table: permiso.estado)
        public const string DbLeavePending = "Pendiente";
        public const string DbLeaveApproved = "Aprobado";
        public const string DbLeaveRejected = "Rechazado";
        public const string ApiLeavePending = "Pending";
        public const string ApiLeaveApproved = "Approved";
        public const string ApiLeaveRejected = "Rejected";

        // Leave request types (table: permiso.tipo)
        public const string DbLeaveAbsence = "Ausencia";
        public const string DbLeaveVacation = "Vacaciones";
        public const string DbLeaveSick = "Enfermedad";
        public const string DbLeaveOther = "Otro";
        public const string ApiLeaveAbsence = "Absence";
        public const string ApiLeaveVacation = "Vacation";
        public const string ApiLeaveSick = "Sick Leave";
        public const string ApiLeaveOther = "Other";

        public static bool IsClockIn(string? value) =>
            string.Equals(value, DbClockIn, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, ApiClockIn, StringComparison.OrdinalIgnoreCase);

        public static bool IsClockOut(string? value) =>
            string.Equals(value, DbClockOut, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, ApiClockOut, StringComparison.OrdinalIgnoreCase);

        public static string ToClockTypeApi(string? dbValue)
        {
            if (IsClockIn(dbValue)) return ApiClockIn;
            if (IsClockOut(dbValue)) return ApiClockOut;
            return dbValue ?? string.Empty;
        }

        public static string ToClockTypeDb(string? apiValue)
        {
            if (IsClockIn(apiValue)) return DbClockIn;
            if (IsClockOut(apiValue)) return DbClockOut;
            return apiValue?.Trim() ?? string.Empty;
        }

        public static string ToDayStatusApi(string? dbValue) =>
            (dbValue ?? string.Empty).Trim().ToUpperInvariant() switch
            {
                DbDayAbsent or ApiDayAbsent => ApiDayAbsent,
                DbDayNonWorking or ApiDayNonWorking => ApiDayNonWorking,
                DbDayMajorDelay or ApiDayMajorDelay => ApiDayMajorDelay,
                DbDayMinorDelay or ApiDayMinorDelay => ApiDayMinorDelay,
                DbDayHighOvertime or ApiDayHighOvertime => ApiDayHighOvertime,
                DbDayNormalOvertime or ApiDayNormalOvertime => ApiDayNormalOvertime,
                DbDayNormal => ApiDayNormal,
                _ => dbValue ?? string.Empty
            };

        public static bool IsLeavePending(string? value) =>
            string.Equals(value, DbLeavePending, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, ApiLeavePending, StringComparison.OrdinalIgnoreCase);

        public static string ToLeaveStatusApi(string? dbValue) =>
            (dbValue ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "pendiente" or "pending" => ApiLeavePending,
                "aprobado" or "approved" => ApiLeaveApproved,
                "rechazado" or "rejected" => ApiLeaveRejected,
                _ => dbValue ?? string.Empty
            };

        public static string ToLeaveTypeApi(string? dbValue) =>
            (dbValue ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "ausencia" or "absence" => ApiLeaveAbsence,
                "vacaciones" or "vacation" => ApiLeaveVacation,
                "enfermedad" or "sick leave" or "sick" => ApiLeaveSick,
                "otro" or "other" => ApiLeaveOther,
                _ => dbValue ?? string.Empty
            };

        public static string ToLeaveTypeDb(string? apiValue) =>
            (apiValue ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "absence" or "ausencia" => DbLeaveAbsence,
                "vacation" or "vacaciones" => DbLeaveVacation,
                "sick leave" or "sick" or "enfermedad" => DbLeaveSick,
                "other" or "otro" => DbLeaveOther,
                _ => apiValue?.Trim() ?? DbLeaveAbsence
            };
    }
}
