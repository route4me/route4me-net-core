using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.DataTypes.V5.TelematicsPlatform;
using Route4MeSDK.QueryTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>
    ///     The V5 telematics connection methods. They called a mock server, not the Route4Me API, so they no
    ///     longer send requests: each one returns null and a <see cref="ResultResponse" /> that says so.
    /// </summary>
    public class TelematicsManagerV5 : Route4MeManagerBase
    {
        private const string Unavailable =
            "This method called a mock server and never worked with a real account. It no longer sends a request.";

        internal const string GetConnectionsUnavailable = Unavailable;

        internal const string GetConnectionUnavailable =
            Unavailable + " Use the method Route4MeManager.GetTelematicsConnection or its async version instead.";

        internal const string RegisterConnectionUnavailable =
            Unavailable + " Use the method Route4MeManager.CreateTelematicsConnection or its async version instead.";

        internal const string DeleteConnectionUnavailable =
            Unavailable + " Use the method Route4MeManager.DeleteTelematicsConnection or its async version instead.";

        internal const string UpdateConnectionUnavailable =
            Unavailable + " Use the method Route4MeManager.UpdateTelematicsConnection or its async version instead.";

        public TelematicsManagerV5(string apiKey) : base(apiKey)
        {
        }

        public TelematicsManagerV5(string apiKey, ILogger logger) : base(apiKey, logger)
        {
        }

        #region Connection

        /// <summary>
        ///     Get all registered telematics connections.
        /// </summary>
        /// <param name="resultResponse">Error response: the method is not available</param>
        /// <returns>Always null</returns>
        [Obsolete(GetConnectionsUnavailable)]
        public Connection[] GetTelematicsConnections(out ResultResponse resultResponse)
        {
            resultResponse = CreateUnavailableResponse(GetConnectionsUnavailable);

            return null;
        }

        /// <summary>
        ///     Get all registered telematics connections.
        /// </summary>
        /// <returns>Always null and the error response</returns>
        [Obsolete(GetConnectionsUnavailable)]
        public Task<Tuple<Connection[], ResultResponse>> GetTelematicsConnectionsAsync()
        {
            return Task.FromResult(new Tuple<Connection[], ResultResponse>(null, CreateUnavailableResponse(GetConnectionsUnavailable)));
        }

        /// <summary>
        ///     Get a telematics connection by specified access token
        /// </summary>
        /// <param name="connectionParams">
        ///     The telematics query paramaters
        ///     as ConnectionPaameters type object
        /// </param>
        /// <param name="resultResponse">Error response: the method is not available</param>
        /// <returns>Always null</returns>
        [Obsolete(GetConnectionUnavailable)]
        public Connection GetTelematicsConnectionByToken(ConnectionParameters connectionParams,
            out ResultResponse resultResponse)
        {
            resultResponse = CreateUnavailableResponse(GetConnectionUnavailable);

            return null;
        }

        /// <summary>
        ///     Get a telematics connection by specified access token
        /// </summary>
        /// <param name="connectionParams">
        ///     The telematics query paramaters
        ///     as ConnectionPaameters type object
        /// </param>
        /// <returns>Always null and the error response</returns>
        [Obsolete(GetConnectionUnavailable)]
        public Task<Tuple<Connection, ResultResponse>> GetTelematicsConnectionByTokenAsync(ConnectionParameters connectionParams)
        {
            return Task.FromResult(new Tuple<Connection, ResultResponse>(null, CreateUnavailableResponse(GetConnectionUnavailable)));
        }

        /// <summary>
        ///     Register a telematics connection.
        /// </summary>
        /// <param name="connectionParams">
        ///     The telematics query paramaters
        ///     as ConnectionPaameters type object
        /// </param>
        /// <param name="resultResponse">Error response: the method is not available</param>
        /// <returns>Always null</returns>
        [Obsolete(RegisterConnectionUnavailable)]
        public Connection RegisterTelematicsConnection(ConnectionParameters connectionParams,
            out ResultResponse resultResponse)
        {
            resultResponse = CreateUnavailableResponse(RegisterConnectionUnavailable);

            return null;
        }

        /// <summary>
        ///     Register a telematics connection.
        /// </summary>
        /// <param name="connectionParams">
        ///     The telematics query paramaters
        ///     as ConnectionPaameters type object
        /// </param>
        /// <returns>Always null and the error response</returns>
        [Obsolete(RegisterConnectionUnavailable)]
        public Task<Tuple<Connection, ResultResponse>> RegisterTelematicsConnectionAsync(ConnectionParameters connectionParams)
        {
            return Task.FromResult(new Tuple<Connection, ResultResponse>(null, CreateUnavailableResponse(RegisterConnectionUnavailable)));
        }

        /// <summary>
        ///     Delete telematics connection account by specified access token.
        /// </summary>
        /// <param name="connectionParams">
        ///     The telematics query paramaters
        ///     as ConnectionPaameters type object
        /// </param>
        /// <param name="resultResponse">Error response: the method is not available</param>
        /// <returns>Always null</returns>
        [Obsolete(DeleteConnectionUnavailable)]
        public Connection DeleteTelematicsConnection(ConnectionParameters connectionParams,
            out ResultResponse resultResponse)
        {
            resultResponse = CreateUnavailableResponse(DeleteConnectionUnavailable);

            return null;
        }

        /// <summary>
        ///     Delete telematics connection account by specified access token.
        /// </summary>
        /// <param name="connectionParams">
        ///     The telematics query paramaters
        ///     as ConnectionPaameters type object
        /// </param>
        /// <returns>Always null and the error response</returns>
        [Obsolete(DeleteConnectionUnavailable)]
        public Task<Tuple<Connection, ResultResponse>> DeleteTelematicsConnectionAsync(ConnectionParameters connectionParams)
        {
            return Task.FromResult(new Tuple<Connection, ResultResponse>(null, CreateUnavailableResponse(DeleteConnectionUnavailable)));
        }

        /// <summary>
        ///     Update telemetics connection's account
        /// </summary>
        /// <param name="connectionParams">
        ///     The telematics query paramaters
        ///     as ConnectionPaameters type object
        /// </param>
        /// <param name="resultResponse">Error response: the method is not available</param>
        /// <returns>Always null</returns>
        [Obsolete(UpdateConnectionUnavailable)]
        public Connection UpdateTelematicsConnection(ConnectionParameters connectionParams,
            out ResultResponse resultResponse)
        {
            resultResponse = CreateUnavailableResponse(UpdateConnectionUnavailable);

            return null;
        }

        /// <summary>
        ///     Update telemetics connection's account
        /// </summary>
        /// <param name="connectionParams">
        ///     The telematics query paramaters
        ///     as ConnectionPaameters type object
        /// </param>
        /// <returns>Always null and the error response</returns>
        [Obsolete(UpdateConnectionUnavailable)]
        public Task<Tuple<Connection, ResultResponse>> UpdateTelematicsConnectionAsync(ConnectionParameters connectionParams)
        {
            return Task.FromResult(new Tuple<Connection, ResultResponse>(null, CreateUnavailableResponse(UpdateConnectionUnavailable)));
        }

        #endregion

        private static ResultResponse CreateUnavailableResponse(string message)
        {
            return new ResultResponse
            {
                Status = false,
                Messages = new Dictionary<string, string[]>
                {
                    {"Error", new[] {message}}
                }
            };
        }
    }
}