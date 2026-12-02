using System.Globalization;
using Altinn.AMUI.Core.Models.Connections;

namespace Altinn.AMUI.Core.Helpers
{
    /// <summary>
    /// Utility methods for validating person identifiers.
    /// </summary>
    public static class PersonIdentifierUtils
    {
        /// <summary>
        /// Formats a person's date of birth as <c>dd.MM.yyyy</c> (e.g. "1966-12-25" =&gt;
        /// "25.12.1966"). Used as the recipient identifier for persons in the delegated-rights
        /// export, where the full national identity number is not available (and must not be
        /// exposed). The personal-number part is never included.
        /// </summary>
        /// <param name="dateOfBirth">The date of birth in ISO format (yyyy-MM-dd).</param>
        /// <returns>The formatted birth date, or <see cref="string.Empty"/> when the date cannot be parsed.</returns>
        public static string FormatDateOfBirth(string dateOfBirth)
        {
            if (string.IsNullOrWhiteSpace(dateOfBirth))
            {
                return string.Empty;
            }

            if (DateTime.TryParse(dateOfBirth, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed))
            {
                return parsed.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
            }

            return string.Empty;
        }

        /// <summary>
        /// Checks whether a person identifier is a valid SSN (11 digits).
        /// </summary>
        /// <param name="personIdentifier">The person identifier.</param>
        /// <returns><c>true</c> when the identifier is exactly 11 digits.</returns>
        public static bool IsValidSsn(string personIdentifier)
        {
            return personIdentifier.Length == 11 && personIdentifier.All(char.IsDigit);
        }

        /// <summary>
        /// Checks whether a person identifier contains only digits.
        /// </summary>
        /// <param name="personIdentifier">The person identifier.</param>
        /// <returns><c>true</c> when all characters are digits.</returns>
        public static bool IsDigitsOnly(string personIdentifier)
        {
            return !string.IsNullOrEmpty(personIdentifier) && personIdentifier.All(char.IsDigit);
        }

        /// <summary>
        /// Checks whether a person identifier is a valid username.
        /// </summary>
        /// <param name="personIdentifier">The person identifier.</param>
        /// <returns><c>true</c> when the username is at least 6 characters.</returns>
        public static bool IsValidUsername(string personIdentifier)
        {
            return personIdentifier.Length >= 6;
        }

        /// <summary>
        /// Checks whether a person identifier has a valid format.
        /// Digits-only identifiers must be a valid SSN, otherwise username rules apply.
        /// </summary>
        /// <param name="personIdentifier">The person identifier.</param>
        /// <returns><c>true</c> when the format is valid.</returns>
        public static bool IsValidPersonIdentifier(string personIdentifier)
        {
            if (string.IsNullOrWhiteSpace(personIdentifier))
            {
                return false;
            }

            return IsDigitsOnly(personIdentifier)
                ? IsValidSsn(personIdentifier)
                : IsValidUsername(personIdentifier);
        }

        /// <summary>
        /// Returns a copy of the person input with surrounding whitespace and quotes removed,
        /// after checking that both fields are present and the person identifier has a valid format.
        /// </summary>
        /// <param name="personInput">The person input to clean.</param>
        /// <returns>The cleaned person input.</returns>
        /// <exception cref="ArgumentException">Thrown when a field is missing or the person identifier is invalid.</exception>
        public static PersonInput CleanPersonInput(PersonInput personInput)
        {
            string personIdentifierCleaned = personInput?.PersonIdentifier?.Trim().Replace("\"", string.Empty);
            string lastnameCleaned = personInput?.LastName?.Trim().Replace("\"", string.Empty);

            if (string.IsNullOrWhiteSpace(personIdentifierCleaned) || string.IsNullOrWhiteSpace(lastnameCleaned))
            {
                throw new ArgumentException("PersonInput requires both personIdentifier and lastName.");
            }

            if (!IsValidPersonIdentifier(personIdentifierCleaned))
            {
                throw new ArgumentException("Invalid person identifier format");
            }

            return new PersonInput
            {
                PersonIdentifier = personIdentifierCleaned,
                LastName = lastnameCleaned,
            };
        }
    }
}
