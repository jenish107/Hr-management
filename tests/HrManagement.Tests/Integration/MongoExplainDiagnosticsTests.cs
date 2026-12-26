using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;
using Xunit.Abstractions;

namespace HrManagement.Tests.Integration;

/// <summary>
/// Read-only diagnostics against local MongoDB (127.0.0.1:27017 / HrManagementDb).
/// Never inserts, updates, or deletes data.
/// </summary>
public class MongoExplainDiagnosticsTests(ITestOutputHelper output)
{
    private const string ConnectionString = "mongodb://localhost:27017";
    private const string DatabaseName = "HrManagementDb";

    [Fact]
    public async Task InspectTopologyAndExplainKeyQueries()
    {
        var settings = MongoClientSettings.FromConnectionString(ConnectionString);
        settings.ServerSelectionTimeout = TimeSpan.FromSeconds(3);
        var client = new MongoClient(settings);
        var db = client.GetDatabase(DatabaseName);

        // 1. Check topology (standalone vs replica set)
        var hello = await db.RunCommandAsync<BsonDocument>(new BsonDocument("hello", 1));
        var isReplicaSet = hello.Contains("setName");
        output.WriteLine($"TOPOLOGY: {(isReplicaSet ? $"ReplicaSet ({hello["setName"]})" : "Standalone (multi-document transactions NOT supported)")}");

        // 2. Run read-only explain("executionStats") on key queries
        var explains = new (string Label, BsonDocument Command)[]
        {
            ("employees dept+status+sort", new BsonDocument
            {
                { "explain", new BsonDocument
                    {
                        { "find", "employees" },
                        { "filter", new BsonDocument { { "DepartmentId", 1 }, { "Status", "Active" } } },
                        { "sort", new BsonDocument("_id", -1) },
                        { "limit", 20 }
                    }
                },
                { "verbosity", "executionStats" }
            }),
            ("employees hiredate sort (dashboard)", new BsonDocument
            {
                { "explain", new BsonDocument
                    {
                        { "find", "employees" },
                        { "sort", new BsonDocument { { "HireDate", -1 }, { "_id", -1 } } },
                        { "limit", 5 }
                    }
                },
                { "verbosity", "executionStats" }
            }),
            ("attendance date+status count", new BsonDocument
            {
                { "explain", new BsonDocument
                    {
                        { "find", "attendance_records" },
                        { "filter", new BsonDocument { { "Date", DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd") }, { "Status", new BsonDocument("$in", new BsonArray { "Present", "Remote", "Late" }) } } }
                    }
                },
                { "verbosity", "executionStats" }
            }),
            ("attendance list sort date desc", new BsonDocument
            {
                { "explain", new BsonDocument
                    {
                        { "find", "attendance_records" },
                        { "sort", new BsonDocument { { "Date", -1 }, { "_id", -1 } } },
                        { "limit", 20 }
                    }
                },
                { "verbosity", "executionStats" }
            }),
            ("leaves overlap check", new BsonDocument
            {
                { "explain", new BsonDocument
                    {
                        { "find", "leave_requests" },
                        { "filter", new BsonDocument
                            {
                                { "EmployeeId", 1 },
                                { "Status", new BsonDocument("$in", new BsonArray { "Pending", "Approved" }) },
                                { "StartDate", new BsonDocument("$lte", "2026-12-31") },
                                { "EndDate", new BsonDocument("$gte", "2026-01-01") }
                            }
                        }
                    }
                },
                { "verbosity", "executionStats" }
            }),
            ("audit_logs actor+ts", new BsonDocument
            {
                { "explain", new BsonDocument
                    {
                        { "find", "audit_logs" },
                        { "filter", new BsonDocument("ActorUserId", 1) },
                        { "sort", new BsonDocument { { "TimestampUtc", -1 }, { "_id", -1 } } },
                        { "limit", 30 }
                    }
                },
                { "verbosity", "executionStats" }
            }),
            ("audit_logs module+action+ts", new BsonDocument
            {
                { "explain", new BsonDocument
                    {
                        { "find", "audit_logs" },
                        { "filter", new BsonDocument { { "Module", "Employees" }, { "Action", "employee.updated" } } },
                        { "sort", new BsonDocument { { "TimestampUtc", -1 }, { "_id", -1 } } },
                        { "limit", 30 }
                    }
                },
                { "verbosity", "executionStats" }
            })
        };

        foreach (var (label, cmd) in explains)
        {
            var result = await db.RunCommandAsync<BsonDocument>(cmd);
            var stats = result["executionStats"].AsBsonDocument;
            var winning = result["queryPlanner"]["winningPlan"].AsBsonDocument;
            var stage = FindStage(winning);

            output.WriteLine($"QUERY: {label}");
            output.WriteLine($"  Plan: {stage} | nReturned={stats["nReturned"]} | totalKeysExamined={stats["totalKeysExamined"]} | totalDocsExamined={stats["totalDocsExamined"]} | timeMs={stats["executionTimeMillis"]}");
        }

        Assert.True(true);
    }

    private static string FindStage(BsonDocument plan)
    {
        if (plan.Contains("stage"))
        {
            var stage = plan["stage"].AsString;
            if (stage == "IXSCAN" && plan.Contains("indexName"))
            {
                return $"IXSCAN ({plan["indexName"].AsString})";
            }
            if (plan.Contains("inputStage") && plan["inputStage"].IsBsonDocument)
            {
                return $"{stage} -> {FindStage(plan["inputStage"].AsBsonDocument)}";
            }
            return stage;
        }
        return plan.ToJson();
    }
}

