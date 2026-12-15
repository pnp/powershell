using PnP.PowerShell.Commands.Model.Graph;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PnP.PowerShell.Commands.Model.Teams
{
    /// <summary>
    /// Defines Team for automated provisiong/update of Microsoft Teams
    /// </summary>
    public class Team
    {
        #region Public Members

        public string DisplayName { get; set; }

        public string Classification { get; set; }
        /// <summary>
        /// The Fun Settings for the Team
        /// </summary>
        public TeamFunSettings FunSettings { get; set; }

        /// <summary>
        /// The Guest Settings for the Team
        /// </summary>
        public TeamGuestSettings GuestSettings { get; set; }

        /// <summary>
        /// The Members Settings for the Team
        /// </summary>
        public TeamMemberSettings MemberSettings { get; set; }

        /// <summary>
        /// The Messaging Settings for the Team
        /// </summary>
        public TeamMessagingSettings MessagingSettings { get; set; }

        /// <summary>
        /// The Discovery Settings for the Team
        /// </summary>
        public TeamDiscoverySettings DiscoverySettings { get; set; }

        /// <summary>
        /// Defines the Security settings for the Team
        /// </summary>
        public TeamSecurity Security { get; set; }

        ///// <summary>
        ///// Defines the Channels for the Team
        ///// </summary>
        //public List<TeamChannel> Channels { get; private set; } = new List<TeamChannel>();

        /// <summary>
        /// Defines the Apps to install or update on the Team
        /// </summary>
        public List<TeamAppInstance> Apps { get; private set; } = new List<TeamAppInstance>();

        [JsonConverter(typeof(TeamSpecializationConverter))]
        public TeamSpecialization Specialization { get; set; }

        /// <summary>
        /// Declares the ID of the targt Group/Team to update, optional attribute. Cannot be used together with CloneFrom.
        /// </summary>
        public string GroupId { get; set; }

        /// <summary>
        /// Declares the ID of another Team to Clone the current Team from
        /// </summary>
        public string CloneFrom { get; set; }

        /// <summary>
        /// Declares whether the Team is archived or not
        /// </summary>
        public bool? IsArchived { get; set; }

        /// <summary>
        /// Declares the nickname for the Team, optional attribute
        /// </summary>
        public string MailNickname { get; set; }

        /// <summary>
        /// Declares the description for the team
        /// </summary>
        public string Description { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public GroupVisibility Visibility { get; set; }

        /// <summary>
        /// Web URL of the team
        /// </summary>
        public string WebUrl { get; set; }

        /// <summary>
        /// Internal unique ID of the team
        /// </summary>
        public string InternalId { get; set; }

        /// <summary>
        /// Date when the team was created
        /// </summary>
        public DateTimeOffset? CreatedDateTime { get; set; }

        /// <summary>
        /// The summary for the Team
        /// </summary>
        public TeamSummary Summary { get; set; }

        /// <summary>
        /// Tenant ID of the team
        /// </summary>
        public string TenantId { get; set; }

        /// <summary>
        /// Whether the Team membership is limited to owners
        /// </summary>
        public bool? IsMembershipLimitedToOwners { get; set; }

        #endregion
    }

    /// <summary>
    /// The Specialization for the Team
    /// </summary>
    public enum TeamSpecialization
    {
        /// <summary>
        /// Default type for a team which gives the standard team experience
        /// </summary>
        None,
        /// <summary>
        /// Team created by an education user. All teams created by education user are of type Edu.
        /// </summary>
        EducationStandard,
        /// <summary>
        /// Team experience optimized for a class. This enables segmentation of features across O365.
        /// </summary>
        EducationClass,
        /// <summary>
        /// Team experience optimized for a PLC. Learn more about PLC here.
        /// </summary>
        EducationProfessionalLearningCommunity,
        /// <summary>
        /// Team type for an optimized experience for staff in an organization, where a staff leader, like a principal, is the admin and teachers are members in a team that comes with a specialized notebook.
        /// </summary>
        EducationStaff,
        /// <summary>
        /// Indicates a value returned by Microsoft Graph that is not known by this version of PnP PowerShell.
        /// </summary>
        UnknownFutureValue = 7
    }

    /// <summary>
    /// Converts the team specialization returned by Microsoft Graph. Graph can
    /// return a null or unknown value shortly after a team is created, which
    /// must not fail deserialization of the whole team.
    /// </summary>
    internal class TeamSpecializationConverter : JsonConverter<TeamSpecialization>
    {
        public override TeamSpecialization Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                return TeamSpecialization.None;
            }

            if (reader.TokenType == JsonTokenType.Number)
            {
                return reader.TryGetInt32(out var numericValue) && Enum.IsDefined(typeof(TeamSpecialization), numericValue)
                    ? (TeamSpecialization)numericValue
                    : TeamSpecialization.UnknownFutureValue;
            }

            var value = reader.GetString();
            if (string.IsNullOrWhiteSpace(value))
            {
                return TeamSpecialization.None;
            }

            return Enum.TryParse<TeamSpecialization>(value, true, out var specialization) && Enum.IsDefined(typeof(TeamSpecialization), specialization)
                ? specialization
                : TeamSpecialization.UnknownFutureValue;
        }

        public override void Write(Utf8JsonWriter writer, TeamSpecialization value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.ToString());
        }
    }


    public class JoinedTeam
    {
        #region Public Members

        public Guid Id { get; set; }

        public string DisplayName { get; set; }

        /// <summary>
        /// Declares whether the Team is archived or not
        /// </summary>
        public bool? IsArchived { get; set; }

        /// <summary>
        /// Declares the description for the team
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Tenant ID of the team
        /// </summary>
        public Guid TenantId { get; set; }

        #endregion
    }
}
