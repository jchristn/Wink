namespace Wink.Relay.Server.Routes
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Reflection;
    using System.Text.Json.Serialization;
    using Wink.Relay.Core.Requests;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Fills a typed query from the query string and documents its parameters, so that every list route accepts the same
    /// filters on GET and on POST.
    /// </summary>
    public static class QueryBinder
    {
        #region Public-Methods

        /// <summary>
        /// Read a query from the query string. Names ignore case, and unknown names are ignored.
        /// </summary>
        /// <typeparam name="T">Query type.</typeparam>
        /// <param name="context">HTTP context.</param>
        /// <returns>Query.</returns>
        /// <exception cref="ArgumentException">Thrown when a value has the wrong type.</exception>
        public static T Bind<T>(HttpContextBase context) where T : EnumerationQuery, new()
        {
            T query = new T();
            foreach (PropertyInfo property in Properties(typeof(T)))
            {
                string name = ParameterName(property);
                Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                object? value;
                if (type == typeof(DateTime)) value = RouteHelpers.QueryDate(context, name);
                else if (type == typeof(int)) value = RouteHelpers.QueryInt(context, name);
                else if (type == typeof(bool)) value = RouteHelpers.QueryBool(context, name);
                else if (type.IsEnum) value = ParseEnum(type, name, RouteHelpers.Query(context, name));
                else value = RouteHelpers.Query(context, name);
                if (value != null) property.SetValue(query, value);
            }

            return query;
        }

        /// <summary>
        /// Document the query parameters of a list route.
        /// </summary>
        /// <param name="type">Query type.</param>
        /// <param name="metadata">Route metadata.</param>
        /// <returns>The same metadata.</returns>
        public static OpenApiRouteMetadata Describe(Type type, OpenApiRouteMetadata metadata)
        {
            foreach (PropertyInfo property in Properties(type))
            {
                metadata.WithParameter(OpenApiParameterMetadata.Query(ParameterName(property), Description(property), false, OpenApiSchemaFactory.For(property.PropertyType)));
            }

            return metadata;
        }

        #endregion

        #region Private-Methods

        private static IEnumerable<PropertyInfo> Properties(Type type)
        {
            return type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite && p.GetCustomAttribute<JsonIgnoreAttribute>() == null);
        }

        private static string ParameterName(PropertyInfo property)
        {
            return Char.ToLowerInvariant(property.Name[0]).ToString(CultureInfo.InvariantCulture) + property.Name.Substring(1);
        }

        private static object? ParseEnum(Type type, string name, string? value)
        {
            if (String.IsNullOrWhiteSpace(value)) return null;
            string? match = Enum.GetNames(type).FirstOrDefault(n => String.Equals(n, value.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match == null) throw new ArgumentException("Query parameter '" + name + "' must be one of: " + String.Join(", ", Enum.GetNames(type)) + ".");
            return Enum.Parse(type, match);
        }

        private static string Description(PropertyInfo property)
        {
            switch (property.Name)
            {
                case nameof(EnumerationQuery.MaxResults):
                    return "Records per page, 1 to 1000. Default 100.";
                case nameof(EnumerationQuery.Skip):
                    return "Records to skip. Ignored with a continuation token.";
                case nameof(EnumerationQuery.ContinuationToken):
                    return "ContinuationToken from the previous page.";
                case nameof(EnumerationQuery.Ordering):
                    return "Result order.";
                case nameof(EnumerationQuery.Search):
                    return "Text to find, ignoring case.";
                case nameof(EnumerationQuery.CreatedAfterUtc):
                    return "Created at or after this time (ISO 8601).";
                case nameof(EnumerationQuery.CreatedBeforeUtc):
                    return "Created before this time (ISO 8601).";
                default:
                    return "Filter by " + property.Name + ".";
            }
        }

        #endregion
    }
}
