// Engine-independent gameplay logic starter. Wire to Unity input, NPCs and providers.
// Config values are gameplay fixtures, not actual regulatory limits.
using System;
using System.Collections.Generic;

namespace Angkot3D {
 public sealed class Passenger { public readonly string Id, Destination; public readonly int Fare;
   public Passenger(string id,string destination,int fare) { Id=id; Destination=destination; Fare=fare; }
 }
 public sealed class AngkotState {
   public int Capacity {get;} public int Cash {get; private set;} public int Revenue {get;private set;}
   public int FuelExpense {get;private set;} public int SetoranTarget {get;}
   public float Fuel {get;private set;} public float TankCapacity {get;}
   public float NominalKmPerLiter {get;}=7f;
   public float ReserveLiters {get;}=0.5f;
   public bool EngineRunning {get;private set;}=true;
   public bool EngineOutOfFuel=>Fuel<=0f;
   public bool StopEngine(){if(Speed>0.05f)return false;EngineRunning=false;return true;}
   public bool StartEngine(){if(Fuel<=0||CollisionStopRequired||Condition<40)return false;EngineRunning=true;return true;}
   public bool FuelLow=>Fuel<=1.4f;
   public float EstimatedRangeKm=>Fuel*NominalKmPerLiter;
   readonly HashSet<string> fuelStops=new HashSet<string>{"C","VETERAN","PAJAJARAN","SINDANG_BARANG"};
   public void RegisterFuelStop(string id){if(!string.IsNullOrWhiteSpace(id))fuelStops.Add(id);}
   public bool CanReachFuelStop(string id,float routeDistanceKm,bool includeReserve=true){
     return fuelStops.Contains(id)&&routeDistanceKm>=0&&routeDistanceKm<=Math.Max(0,Fuel-(includeReserve?ReserveLiters:0))*NominalKmPerLiter;
   }
   public void ConsumeDrivingFuel(float distanceKm,float idleMinutes,float congestionMultiplier=1f){
     ConsumeFuel(Math.Max(0,distanceKm)/NominalKmPerLiter*Math.Max(1,congestionMultiplier)+Math.Max(0,idleMinutes)*0.02f);
   }
   public enum TurnSignal { Off, Left, Right }
   public TurnSignal Signal {get;private set;}
   public enum ImpactZone { Front, Left, Right, Rear }
   public int Condition {get; private set;}=100;
   public int RepairEstimate {get; private set;}
   public int RepairExpense {get; private set;}
   public bool CollisionStopRequired {get;private set;}
   public int CollisionCount {get;private set;}
   public ImpactZone LastImpactZone {get;private set;}
   readonly HashSet<string> contactEpisodes=new HashSet<string>();
   public bool IsManeuverSafe(TurnSignal requested,bool spaceClear,bool mirrorChecked) =>
       requested!=TurnSignal.Off && Signal==requested && spaceClear && mirrorChecked;
   // Call from physics contact event only, once per episode, after threshold filtering.
   // No fabricated automatic crash: unsafe signal use changes NPC gap/yield behavior,
   // but actual trajectory overlap/contact causes damage.
   public bool RegisterCollision(string id, ImpactZone zone, float deltaSpeedMps, bool playerUnsafeManeuver){
     if(string.IsNullOrWhiteSpace(id)||float.IsNaN(deltaSpeedMps)||deltaSpeedMps<0.8f||!contactEpisodes.Add(id))return false;
     int damage=Math.Max(1,Math.Min(100,(int)Math.Ceiling(deltaSpeedMps*6f)));
     Condition=Math.Max(0,Condition-damage);RepairEstimate+=damage*1000;
     LastImpactZone=zone;CollisionCount++;CollisionStopRequired=true;Speed=0;EngineRunning=false;Signal=TurnSignal.Off;
     RoadPressure=Clamp(RoadPressure+20);Patience=Clamp(Patience-15);
     if(playerUnsafeManeuver)Reputation=Math.Max(0,Reputation-5);
     return true;
   }
   // Inspection is explicit and only allows continued trip for drivable vehicle.
   public bool CompleteSafetyInspection(bool safeToDrive){
     if(!safeToDrive||Condition<40)return false;
     CollisionStopRequired=false;return true;
   }
   public bool RepairAtWorkshop(bool atWorkshop){
     if(!atWorkshop||Speed>0.05f||Cash<RepairEstimate)return false;
     Cash-=RepairEstimate;RepairExpense+=RepairEstimate;RepairEstimate=0;Condition=100;
     CollisionStopRequired=false;return true;
   }
   public bool RedLight {get;private set;}
   public void SetSignal(TurnSignal signal){Signal=signal;}
   public void OnManeuverComplete(){Signal=TurnSignal.Off;}
   public void SetTrafficLight(bool red){RedLight=red;}
   public bool MayCrossStopLine()=>!RedLight && !DoorOpen;
   public bool DoorOpen {get;private set;} public float Speed {get;private set;}
   public float Patience {get;private set;}=100; public float RoadPressure {get;private set;}
   public int Reputation {get;private set;}=100; public int Warnings {get;private set;}
   public string StopId {get;private set;}=""; public bool RestrictedStop {get;private set;}
   readonly List<Passenger> passengers=new List<Passenger>();
   public IReadOnlyList<Passenger> Passengers=>passengers.AsReadOnly();
   public int RemainingSetoran=>Math.Max(0,SetoranTarget-Revenue);
   public AngkotState(int capacity=10,int cash=60000,float fuel=1.7f,float tank=35,int target=80000){
      Capacity=Math.Max(1,capacity);Cash=Math.Max(0,cash);TankCapacity=Math.Max(1,tank);
      Fuel=Math.Min(TankCapacity,Math.Max(0,fuel));SetoranTarget=Math.Max(0,target);
   }
   public bool Arrive(string stopId,bool restricted){ if(Speed>0.05f)return false; StopId=stopId??""; RestrictedStop=restricted; return true; }
   public bool SetDoor(bool open){if(open&&(Speed>0.05f||RestrictedStop||StopId==""))return false;DoorOpen=open;return true;}
   public bool Board(Passenger p){if(p==null||!DoorOpen||RestrictedStop||Speed>0.05f||passengers.Count>=Capacity||passengers.Exists(v=>v.Id==p.Id))return false;passengers.Add(p);return true;}
   public int Alight(){if(!DoorOpen||Speed>0.05f||RestrictedStop)return 0;int fare=0;
    for(int i=passengers.Count-1;i>=0;i--)if(passengers[i].Destination==StopId){fare+=Math.Max(0,passengers[i].Fare);passengers.RemoveAt(i);}
    Revenue+=fare;Cash+=fare;return fare;}
   public bool Depart(float speed){if(DoorOpen||!EngineRunning||Fuel<=0||speed<=0||CollisionStopRequired||Condition<40)return false;Speed=speed;StopId="";RestrictedStop=false;return true;}
   public void Brake(float amount){Speed=Math.Max(0,Speed-Math.Max(0,amount));}
   public void ConsumeFuel(float liters){Fuel=Math.Max(0,Fuel-Math.Max(0,liters));if(Fuel==0){Speed=0;EngineRunning=false;}}
   public bool Refuel(float liters,int pricePerLiter){if(Speed>0.05f||EngineRunning||!fuelStops.Contains(StopId)||liters<=0||pricePerLiter<0||Fuel+liters>TankCapacity)return false;int cost=(int)Math.Ceiling(liters*pricePerLiter);if(Cash<cost)return false;Cash-=cost;FuelExpense+=cost;Fuel+=liters;return true;}
   static float Clamp(float v)=>Math.Min(100,Math.Max(0,v));
   public void Tick(float dt,bool blockingTraffic,bool excessiveWait){dt=Math.Max(0,dt);Patience=Clamp(Patience+(excessiveWait?-8:3)*dt);RoadPressure=Clamp(RoadPressure+(blockingTraffic?10:-6)*dt);}
   public bool EnforceRestrictedStop(){if(!RestrictedStop||Speed>0.05f)return false;Warnings++;Reputation=Math.Max(0,Reputation-2);return true;}
   // Caller deduplicates violation episodes and selects correct legal stop.
 }
}
