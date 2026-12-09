using System;

namespace Route4MeSDK
{
    /// <summary>
    ///     Route4Me infrastructure settings
    ///     Api version 4 hosts constants
    /// </summary>
    public static class R4MEInfrastructureSettings
    {
        #region Api V4

        public const string ApiVersion = "4";

        public const string MainHost = "https://api.route4me.com";

        public const string ApiHost = MainHost + "/api.v4/optimization_problem.php";
        public const string ShowRouteHost = MainHost + "/route4me.php";
        public const string RouteHost = MainHost + "/api.v4/route.php";
        public const string SetGpsHost = MainHost + "/track/set.php";
        public const string GetUsersHost = MainHost + "/api.v4/user.php";
        public const string UserAuthentication = MainHost + "/actions/authenticate.php";
        public const string ValidateSession = MainHost + "/datafeed/session/validate_session.php";
        public const string UserRegistration = MainHost + "/actions/register_action.php";
        public const string UserConfiguration = MainHost + "/api.v4/configuration-settings.php";
        public const string AddRouteNotesHost = MainHost + "/actions/addRouteNotes.php";

        public const string ActivityFeedHost = MainHost + "/api.v4/activity_feed.php";
        public const string GetActivitiesHost = MainHost + "/api/get_activities.php";

        public const string GetAddress = MainHost + "/api.v4/address.php";
        public const string DuplicateRoute = MainHost + "/actions/duplicate_route.php";
        public const string MoveRouteDestination = MainHost + "/actions/route/move_route_destination.php";

        public const string AddressBook = MainHost + "/api.v4/address_book.php";
        public const string AddressBookGroup = MainHost + "/api.v4/address_book_group.php";
        public const string AddressBookGroupSearch = MainHost + "/api/address_book/get_search_group_addresses.php";

        public const string Avoidance = MainHost + "/api.v4/avoidance.php";
        public const string Territory = MainHost + "/api.v4/territory.php";
        public const string Order = MainHost + "/api.v4/order.php";
        public const string OrderCustomField = MainHost + "/api.v4/order_custom_user_fields.php";
        public const string MergeRoutes = MainHost + "/actions/merge_routes.php";
        public const string RouteReoptimize = MainHost + "/api.v3/route/reoptimize_2.php";
        public const string RouteSharing = MainHost + "/actions/route/share_route.php";

        public const string MarkAddressDeparted = MainHost + "/api/route/mark_address_departed.php";
        public const string MarkAddressVisited = MainHost + "/actions/address/update_address_visited.php";

        public const string Geocoder = MainHost + "/api/geocoder.php";
        public const string FastGeocoder = MainHost + "/actions/upload/json-geocode.php";
        public const string SaveGeocodedAddresses = MainHost + "/api/address_book/save_geocoded.php";
        public const string r4meValidator = "https://validator.route4me.com:443/";
        public const string RapidStreetData = "https://rapid.route4me.com/street_data";
        public const string RapidStreetZipcode = "https://rapid.route4me.com/street_data/zipcode";
        public const string RapidStreetService = "https://rapid.route4me.com/street_data/service";

        //public const string AssetTracking = MainHost + "/api/asset/find_route.php";
        public const string AssetTracking = MainHost + "/api.v4/status.php";
        public const string DeviceLocation = MainHost + "/api/track/get_device_location.php";
        public const string UserLocation = MainHost + "/api/track/view_user_locations.php";

        public const string ViewVehicles = MainHost + "/api/vehicles/view_vehicles.php";
        public const string Vehicle_V4_API = MainHost + "/api.v4/vehicle.php";
        public const string Vehicle_V4 = "https://wh.route4me.com/modules/api/vehicles";

        public const string HybridOptimization = MainHost + "/api.v4/hybrid_date_optimization.php";
        public const string HybridDepots = MainHost + "/api/change_hybrid_optimization_depot.php";

        public const string CustomNoteType = MainHost + "/api.v4/note_custom_types.php";

        public const string TelematicsVendorsHost = "https://telematics.route4me.com/api/vendors.php";
        public const string TelematicsRegisterHost = MainHost + "/api.v4/telematics/register.php";
        public const string TelematicsConnection = MainHost + "/api.v4/telematics/connections.php";
        public const string TelematicsVendorsInfo = MainHost + "/api.v4/telematics/vendors.php";

        public const string MemberCapabilities = MainHost + "/api/member/capabilities.php";

        public const string ScheduleCalendar = MainHost + "/api/schedule_calendar_data.php";

        public const string TimePrediction = MainHost + "/api.v4/predict-optimization-time.php";

        public const string GetOrdersUpdate = MainHost + "/api.v4/orders/changes.php";

        #endregion
    }

    /// <summary>
    ///     Route4Me infrastructure settings
    ///     Api version 5 hosts constants
    /// </summary>
    public static class R4MEInfrastructureSettingsV5
    {
        #region Api V5

        public const string ApiVersion = "5";

        public const string MainHost = "https://wh.route4me.com/modules/api/v5.0";
        public const string MainHost51 = "https://wh.route4me.com/modules/api/v5.1";

        public const string MainHostWeb = "https://wh.route4me.com/modules/webapi/v5.0";

        public const string Routes = MainHost + "/routes";
        public const string RoutesList = MainHost + "/routes/list";
        public const string Routes51 = MainHost51 + "/routes";

        public const string RoutesDuplicate = MainHost + "/routes/duplicate";
        public const string RoutesDelete = MainHost + "/routes/delete";
        public const string RoutesMerge = MainHost + "/routes/merge";

        [Obsolete("This endpoint is deprecated and will be removed in a future version.")]
        public const string RoutesPaginate = MainHost + "/routes/paginate";

        [Obsolete("This endpoint is deprecated and will be removed in a future version.")]
        public const string RoutesFallbackPaginate = MainHost + "/routes/fallback/paginate";

        [Obsolete("This endpoint is deprecated and will be removed in a future version.")]
        public const string RoutesFallbackDatatable = MainHost + "/routes/fallback/datatable";

        [Obsolete("This endpoint is deprecated and will be removed in a future version.")]
        public const string RoutesFallback = MainHost + "/routes/fallback";

        public const string RoutesReindexCallback = MainHost + "/routes/reindex-callback";
        public const string RoutesDatatable = MainHost + "/routes/datatable";
        public const string RoutesDatatableConfig = MainHost + "/routes/datatable/config";
        public const string RoutesDatatableConfigFallback = MainHost + "/routes/fallback/datatable/config";
        public const string RouteBreaks = MainHost + "/route-breaks";
        public const string RouteAddressDynamicInsert = MainHost + "/routes/lookup-for-new-destination";
        public const string RouteAddressDynamicInsertAsync = RouteAddressDynamicInsert + "/async";
        public const string RouteAddressDynamicInsertJobStatus = RouteAddressDynamicInsert + "/job-tracker/status";
        public const string RouteAddressDynamicInsertJobResult = RouteAddressDynamicInsert + "/job-tracker/result";
        public const string RouteRefuelSuggestions = MainHost + "/routes/refuel-suggestions";

        [Obsolete("Use RouteCustomDataTemplate and replace {route_id} with the actual route ID.")]
        public const string RouteCustomData = MainHost + "/route-custom-data";

        [Obsolete("Use RouteCustomDataBulkV2 instead.")]
        public const string RouteCustomDataBulk = MainHost + "/route-custom-data/bulk";

        public const string RouteCustomDataTemplate = MainHost + "/routes/{route_id}/custom-data";
        public const string RouteCustomDataBulkV2 = MainHost + "/routes/custom-data/bulk";
        public const string RouteCustomDataKeys = MainHost + "/routes/custom-data/keys";

        public const string TeamUsers = MainHost + "/team/users";

        public const string TeamUsersBulkCreate = MainHost + "/team/bulk-insert";

        public const string DriverReview = MainHost + "/driver-reviews";

        public const string AccountProfile = MainHost + "/profile-api";

        #region Vehicles

        public const string Vehicles = MainHost + "/vehicles";

        public const string VehiclePaginated = MainHost + "/vehicles/paginate";

        public const string VehicleTemporary = MainHost + "/vehicles/assign";

        public const string VehicleExecuteOrder = MainHost + "/vehicles/execute";

        public const string VehicleLocation = MainHost + "/vehicles/location";

        public const string VehicleSyncTelematics = MainHost + "/vehicles/sync/pending";

        public const string VehicleLicense = MainHost + "/vehicles/license";

        public const string VehicleSearch = MainHost + "/vehicles/search";


        public const string VehicleProfiles = MainHost + "/vehicle-profiles";

        public const string VehicleCapacityProfiles = MainHost + "/vehicle-capacity-profiles";


        public const string VehicleBulkActivate = MainHost + "/vehicles/bulk/activate";

        public const string VehicleBulkDeactivate = MainHost + "/vehicles/bulk/deactivate";

        public const string VehicleBulkDelete = MainHost + "/vehicles/bulk/delete";

        public const string VehicleBulkRestore = MainHost + "/vehicles/bulk/restore";

        public const string VehicleBulkUpdate = MainHost + "/vehicles/bulk/update";

        public const string VehicleJobResult = MainHost + "/vehicles/job-tracker/result";

        public const string VehicleJobStatus = MainHost + "/vehicles/job-tracker/status";

        #endregion

        #region Telematics Platform

        public const string StagingHost = "https://virtserver.swaggerhub.com/Route4Me/telematics-gateway/1.0.0";

        public const string TelematicsConnection = StagingHost + "/connections";
        public const string TelematicsConnectionVehicles = StagingHost + "/connections/{connection_token}/vehicles";

        public const string TelematicsAccessToken = StagingHost + "/access-tokens";
        public const string TelematicsAccessTokenSchedules = StagingHost + "/access-token-schedules";

        public const string TelematicsAccessTokenScheduleItems =
            StagingHost + "/access-token-schedules/{schedule_id}/items";

        public const string TelematicsVehicleGroups = StagingHost + "/vehicle-groups";

        public const string TelematicsVehicleGroupsRelation =
            StagingHost + "/vehicle-groups/{vehicle_group_id}/{relation}";

        public const string TelematicsVehiclesRelation = StagingHost + "/vehicles/{vehicle_id}/{relation}";

        public const string TelematicsInfoMembers = StagingHost + "/info/members";
        public const string TelematicsInfoVehicles = StagingHost + "/info/vehicles";
        public const string TelematicsInfoVehicle = StagingHost + "/info/vehicle/{vehicle_id}/track";
        public const string TelematicsInfoModules = StagingHost + "/info/members";

        public const string TelematicsAddresses = StagingHost + "/addresses";

        public const string TelematicsErrors = StagingHost + "/errors";

        public const string TelematicsCustomerNotifications =
            StagingHost + "​/customers​/{customer_id}​/notifications​";

        public const string TelematicsCustomers = StagingHost + "/customers";
        public const string TelematicsCustomerId = StagingHost + "/customers/{customer_id}";

        public const string TelematicsNotificationScheduleItems =
            StagingHost + "/notification-schedules/{notification_schedule_id}/items";

        public const string TelematicsNotificationSchedules = StagingHost + "/notification-schedules";
        public const string TelematicsNotificationScheduleId = StagingHost + "/notification-schedules/{schedule_id}";
        public const string TelematicsOneTimeNotifications = StagingHost + "​/one-time-notifications";

        public const string TelematicsMember = StagingHost;

        public const string TelematicsMemberModules = StagingHost + "​/user-activated-modules";

        public const string TelematicsMemberModuleId = StagingHost + "​/user-activated-modules/{module_id}";

        public const string TelematicsMemberModuleVehicles =
            StagingHost + "​​/user-activated-modules​/{module_id}​/vehicles";

        public const string TelematicsMemberModuleVehicleId =
            StagingHost + "​​​/user-activated-modules​/{module_id}​/vehicles​/{vehicle_id}";

        public const string TelematicsVendors = StagingHost + "​/vendors";
        public const string TelematicsVendorId = StagingHost + "​​/vendors​/{vendor_id}";

        #endregion

        #region Address Book Contacts

        public const string ContactHost = MainHost + "/address-book";

        public const string ContactsGetAll = ContactHost + "/addresses/index/all";
        public const string ContactsGetAllPaginated = ContactHost + "/addresses/index/pagination";
        public const string ContactsGetClusters = ContactHost + "/addresses/index/clustering";
        public const string ContactsFind = ContactHost + "/addresses/show";
        public const string ContactsAddNew = ContactHost + "/addresses";
        public const string ContactsAddMultiple = ContactHost + "/addresses/batch-create";
        public const string ContactsUpdateById = ContactHost + "/addresses/{address_id}";
        public const string ContactsUpdateMultiple = ContactHost + "/addresses/batch-update";
        public const string ContactsUpdateByAreas = ContactHost + "/addresses/update-by-areas";
        public const string ContactsDeleteMultiple = ContactHost + "/addresses/delete";
        public const string ContactsDeleteByAreas = ContactHost + "/addresses/delete-by-areas";
        public const string ContactsGetCustomFields = ContactHost + "/addresses/custom-fields";
        public const string ContactsGetDepots = ContactHost + "/addresses/depots";
        public const string ContactsReindexCallback = ContactHost + "/reindex-callback";
        public const string ContactsExport = ContactHost + "/addresses/export";
        public const string ContactsExportByAreas = ContactHost + "/addresses/export-by-areas";
        public const string ContactsExportByAreaIds = ContactHost + "/addresses/export-by-area-ids";
        public const string ContactsGetAsyncJobStatus = ContactHost + "/job-tracker/status";
        public const string ContactsGetAsyncJobResult = ContactHost + "/job-tracker/result";
        public const string AddressBookDepots = ContactHost + "/addresses/depots";

        #endregion

        #region Locations

        public const string LocationsListCombined = ContactHost + "/locations/list/combined";
        public const string LocationsList = ContactHost + "/locations/list";
        public const string LocationsClustering = ContactHost + "/locations/clustering";
        public const string LocationsHeatmap = ContactHost + "/locations/heatmap";
        public const string LocationsTerritories = ContactHost + "/locations/territories";
        public const string LocationsExportColumns = ContactHost + "/locations/export/columns";
        public const string LocationsExport = ContactHost + "/locations/export";

        #endregion

        #region Location Types

        public const string LocationTypes = ContactHost + "/locations/types";
        public const string LocationTypeById = ContactHost + "/locations/types/{location_type_id}";

        #endregion

        public const string AddressBarcodes = MainHost + "/address-barcodes";

        #region Orders

        public const string Orders = MainHost + "/orders";
        public const string OrdersArchive = Orders + "/archive";
        public const string OrdersHistory = Orders + "/history";
        public const string OrderGroups = Orders + "/aggregation/combined";
        /// <summary>Assigns an optimization profile to an order aggregation group.</summary>
        public const string OrderGroupProfileAssignment = Orders + "/aggregation/assign-optimization-profile";
        public const string OrdersPlatform = MainHost + "/orders-platform";
        public const string OrdersPlatformCreate = OrdersPlatform + "/create";
        public const string OrdersPlatformBatchUpdateFilter = OrdersPlatform + "/batch-update/filter";
        public static string OrdersPlatformBatchDelete = OrdersPlatform + "/batch-delete";
        public const string OrdersPlatformBatchUpdate = OrdersPlatform + "/batch-update";
        public static string OrdersPlatformBatchCreate = OrdersPlatform + "/batch-create";
        public static string OrdersPlatformCustomUserFields = OrdersPlatform + "/order-custom-user-fields";

        #endregion

        #region Customers

        public const string Customers = MainHost + "/customers";
        public const string CustomersList = Customers + "/list";
        public const string CustomersById = Customers + "/{customer_id}";
        public const string CustomerPriorities = Customers + "/priorities";
        public const string CustomerPriorityById = CustomerPriorities + "/{priority_id}";

        #endregion

        #region Route Status

        public const string RouteStatusMainHost = MainHost + "/route-status";
        public const string RouteStatus = RouteStatusMainHost + "/{routeId}";
        public const string RouteStatusHistory = RouteStatus + "/history";
        public const string RollbackRouteStatus = RouteStatus + "/rollback";
        public const string PlannedRouteStatus = RouteStatusMainHost + "/planned";
        public const string RouteStopStatus = MainHost + "/route-stop-status";

        #endregion

        #region  Schedules

        public const string RecurringRoutes = MainHost + "/recurring-routes";
        public const string Schedules = RecurringRoutes + "/schedules";
        public const string SchedulesPagination = Schedules + "/pagination";

        public const string RouteSchedules = RecurringRoutes + "/route-schedules";
        public const string ScheduledRoutes = RecurringRoutes + "/scheduled-routes";
        public const string RouteSchedulesPagination = RouteSchedules + "/pagination";
        public const string ReplaceRouteSchedules = RouteSchedules + "/replace";
        public const string RouteSchedulesIsCopy = ScheduledRoutes + "/is-copy";
        public const string RouteSchedulesCopies = ScheduledRoutes + "/get-copies";

        public const string MasterRoutes = RecurringRoutes + "/master-routes";

        #endregion

        #region Workflows
        public const string Workflows = MainHost + "/workflows";
        #endregion

        #region Optimization Profiles
        public const string OptimizationProfiles = MainHost + "/optimization-profiles";
        public const string OptimizationProfilesList = OptimizationProfiles + "/data-list";
        public const string OptimizationProfilesSaveEntities = OptimizationProfiles + "/save-entities";
        public const string OptimizationProfilesDeleteEntities = OptimizationProfiles + "/delete-entities";
        public const string OptimizationProfilesGetEntities = OptimizationProfiles + "/get-entities";
        public const string OptimizationProfilesGetEntitiesTemplate = OptimizationProfiles + "/get-entities-template";
        public const string OptimizationProfilesDatatableList = OptimizationProfiles + "/list";
        public const string OptimizationProfilesDatatableConfig = OptimizationProfiles + "/list/config";
        #endregion

        #region Notes
        public const string Notes = MainHost + "/notes";
        public const string NoteById = Notes + "/{note_id}";
        public const string NotesByRoute = Notes + "/route/{route_id}";
        public const string NotesByDestination = Notes + "/destination/{route_destination_id}";
        public const string NotesCustomTypes = Notes + "/custom-types";
        public const string NotesBulkCreate = Notes + "/bulk-create";
        #endregion

        #region Facilities
        public const string Facilities = MainHost + "/facilities";
        public const string FacilityTypes = Facilities + "/types";

        #endregion

        #region Route Destinations

        public const string RouteDestinations = MainHost + "/route-destinations";
        public const string RouteDestinationsById = RouteDestinations + "/{id}";
        public const string RouteDestinationsByOrder = RouteDestinations + "/order/{order_uuid}";
        public const string RouteDestinationsColumns = RouteDestinations + "/columns";
        public const string RouteDestinationsSorting = RouteDestinations + "/sorting";
        public const string RouteDestinationsListFields = RouteDestinations + "/list/fields";
        public const string RouteDestinationsList = RouteDestinations + "/list";
        public const string RouteDestinationsSequence = RouteDestinations + "/sequence";

        #endregion

        #endregion
    }
}