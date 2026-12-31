#pragma once
#include <cstdint>
#include <string>
#include <vector>

namespace gamecore {

struct Vec3 { double x=0, y=0, z=0; Vec3(){} Vec3(double X,double Y,double Z):x(X),y(Y),z(Z){} };
struct Transform { Vec3 position{}; double yaw=0; };
struct InputCommand {
  enum class Type { Move, Look, Jump, Interact, Attack, TakeManualControl };
  Type type; double x=0, y=0, z=0; std::uint64_t sequence=0;
  InputCommand(Type T,double X,double Y,double Z,std::uint64_t S):type(T),x(X),y(Y),z(Z),sequence(S){}
};
struct Event {
  enum class Type { Jumped, Landed, Blocked, Moved, Interacted, StateRestored };
  Type type; std::uint64_t tick=0; std::uint32_t entity=0; std::string detail;
  Event(Type T,std::uint64_t K,std::uint32_t E,const std::string& D):type(T),tick(K),entity(E),detail(D){}
};
struct Aabb { Vec3 min, max; Aabb(){} Aabb(const Vec3& Min,const Vec3& Max):min(Min),max(Max){} };
struct Interactable { std::uint32_t id=0; Vec3 position{}; double radius=1.5; bool activated=false; };
struct Entity {
  std::uint32_t id=0; Transform transform{}; Vec3 velocity{}; double radius=.35; double height=1.8;
  bool grounded=true;
};

struct PresentationBox {
  std::string name;
  Vec3 center;
  Vec3 size;
};

// One neutral-space source for visual-only workshop geometry consumed by both
// engine adapters. Physics and interaction remain defined by WorldSliceLayout.
const std::vector<PresentationBox>& workshop_presentation_boxes();

struct WorldSliceLayout {
  static constexpr double GroundMinX=-4.0;
  static constexpr double GroundMaxX=10.0;
  static constexpr double GroundMinZ=-3.0;
  static constexpr double GroundMaxZ=3.0;
  static constexpr double FenceMinX=0.0;
  static constexpr double FenceMaxX=0.35;
  static constexpr double FenceMinY=0.0;
  static constexpr double FenceMaxY=0.8;
  static constexpr double FenceMinZ=-0.6;
  static constexpr double FenceMaxZ=0.6;
  static constexpr double WorkshopMinX=4.0;
  static constexpr double WorkshopMaxX=4.5;
  static constexpr double WorkshopMinY=0.0;
  static constexpr double WorkshopMaxY=2.0;
  static constexpr double WorkshopMinZ=-2.0;
  static constexpr double WorkshopMaxZ=2.0;
  static constexpr double ArtifactX=3.5;
  static constexpr double ArtifactY=0.9;
  static constexpr double ArtifactZ=0.0;
  static constexpr double ArtifactRadius=1.7;
  static constexpr std::uint32_t ArtifactId=42;
};

class World {
public:
  explicit World(double fixed_dt = 1.0/60.0);
  std::uint32_t add_entity(const Entity& e);
  void add_static_box(const Aabb& b);
  void add_interactable(const Interactable& item);
  bool interact(std::uint32_t id);
  const std::vector<Interactable>& interactables() const;
  void enqueue(const InputCommand& c);
  void step();
  const Entity& player() const;
  const std::vector<Event>& events() const;
  std::string save_snapshot() const;
  bool load_snapshot(const std::string& data);
  std::uint64_t tick() const { return tick_; }
private:
  bool collides(const Vec3& p, double radius, double height) const;
  void process(const InputCommand& c);
  std::vector<Entity> entities_;
  std::vector<Aabb> statics_;
  std::vector<Interactable> interactables_;
  std::vector<InputCommand> queue_;
  std::vector<Event> events_;
  double dt_;
  std::uint64_t tick_=0;
};

void populate_workshop_slice(World& world);

} // namespace gamecore
