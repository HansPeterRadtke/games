#include "game_core.hpp"
#include <algorithm>
#include <cmath>
#include <sstream>
#include <unordered_set>

namespace gamecore {

World::World(double fixed_dt): dt_(fixed_dt) {}
std::uint32_t World::add_entity(const Entity& e){ entities_.push_back(e); return e.id; }
void World::add_static_box(const Aabb& b){ statics_.push_back(b); }
void World::add_interactable(const Interactable& item){ interactables_.push_back(item); }
bool World::interact(std::uint32_t id){
  if(entities_.empty()) return false;
  const auto& p=entities_.front();
  for(auto& item:interactables_){
    if(item.id!=id || item.activated) continue;
    const double dx=p.transform.position.x-item.position.x;
    const double dy=(p.transform.position.y+0.9)-item.position.y;
    const double dz=p.transform.position.z-item.position.z;
    if(dx*dx+dy*dy+dz*dz > item.radius*item.radius) return false;
    item.activated=true;
    events_.push_back(Event(Event::Type::Interacted,tick_,p.id,std::to_string(id)));
    return true;
  }
  return false;
}
const std::vector<Interactable>& World::interactables() const { return interactables_; }
void World::enqueue(const InputCommand& c){ queue_.push_back(c); }

bool World::collides(const Vec3& p, double r, double h) const {
  const double bottom=p.y, top=p.y+h;
  for(const auto& b: statics_) {
    if(top <= b.min.y || bottom >= b.max.y) continue;
    const double cx=std::max(b.min.x, std::min(p.x, b.max.x));
    const double cz=std::max(b.min.z, std::min(p.z, b.max.z));
    const double dx=p.x-cx, dz=p.z-cz;
    if(dx*dx+dz*dz < r*r) return true;
  }
  return false;
}

void World::process(const InputCommand& c){
  if(entities_.empty()) return;
  auto& p=entities_.front();
  if(c.type==InputCommand::Type::Jump && p.grounded){ p.velocity.y=5.0; p.grounded=false; events_.push_back({Event::Type::Jumped,tick_,p.id,"jump"}); }
  if(c.type==InputCommand::Type::Move){
    // Never let malformed engine input poison authoritative state or snapshots.
    if(!std::isfinite(c.x) || !std::isfinite(c.z)) return;
    const double x=std::max(-1.0,std::min(1.0,c.x));
    const double z=std::max(-1.0,std::min(1.0,c.z));
    const double magnitude=std::sqrt(x*x+z*z);
    const double scale=magnitude>1.0 ? 1.0/magnitude : 1.0;
    p.velocity.x=x*scale*3.0; p.velocity.z=z*scale*3.0;
  }
  if(c.type==InputCommand::Type::Interact){
    // Reject malformed IDs before converting floating input to an unsigned integer.
    if(!std::isfinite(c.x) || c.x<0 || c.x>4294967295.0 || std::floor(c.x)!=c.x) return;
    const auto id=static_cast<std::uint32_t>(c.x);
    for(const auto& item:interactables_)
      if(item.id==id){ interact(item.id); break; }
  }
}

void World::step(){
  events_.clear();
  std::stable_sort(queue_.begin(), queue_.end(), [](const InputCommand&a,const InputCommand&b){return a.sequence<b.sequence;});
  for(const auto& c: queue_) process(c);
  queue_.clear();
  if(entities_.empty()){ ++tick_; return; }
  auto& p=entities_.front();
  p.velocity.y -= 9.81*dt_;
  Vec3 next=p.transform.position;
  next.x += p.velocity.x*dt_; next.y += p.velocity.y*dt_; next.z += p.velocity.z*dt_;
  if(next.y < 0){ next.y=0; if(!p.grounded) events_.push_back({Event::Type::Landed,tick_,p.id,"land"}); p.grounded=true; p.velocity.y=0; }
  if(collides(next,p.radius,p.height)){
    next.x=p.transform.position.x; next.z=p.transform.position.z; p.velocity.x=0; p.velocity.z=0;
    events_.push_back({Event::Type::Blocked,tick_,p.id,"static_collider"});
  } else if(next.x!=p.transform.position.x || next.y!=p.transform.position.y || next.z!=p.transform.position.z){
    events_.push_back({Event::Type::Moved,tick_,p.id,"move"});
  }
  p.transform.position=next;
  ++tick_;
}

const Entity& World::player() const { return entities_.front(); }
const std::vector<Event>& World::events() const { return events_; }

std::string World::save_snapshot() const {
  std::ostringstream o; o.precision(17);
  o<<"GCGS2 "<<tick_<<' '<<dt_<<' '<<entities_.size()<<'\n';
  for(const auto&e:entities_) o<<e.id<<' '<<e.transform.position.x<<' '<<e.transform.position.y<<' '<<e.transform.position.z<<' '<<e.transform.yaw<<' '<<e.radius<<' '<<e.height<<' '<<e.velocity.x<<' '<<e.velocity.y<<' '<<e.velocity.z<<' '<<e.grounded<<'\n';
  o<<statics_.size()<<'\n';
  for(const auto&b:statics_) o<<b.min.x<<' '<<b.min.y<<' '<<b.min.z<<' '<<b.max.x<<' '<<b.max.y<<' '<<b.max.z<<'\n';
  o<<interactables_.size()<<'\n';
  for(const auto&v:interactables_) o<<v.id<<' '<<v.position.x<<' '<<v.position.y<<' '<<v.position.z<<' '<<v.radius<<' '<<v.activated<<'\n';
  return o.str();
}

bool World::load_snapshot(const std::string& data){
  // Parse into temporaries so a corrupt or truncated save cannot mutate live state.
  // These bounds also prevent untrusted snapshot counts from allocating huge arrays.
  constexpr std::size_t MaxEntities=4096, MaxBoxes=65536, MaxInteractables=65536;
  if(data.size()>16*1024*1024) return false;
  std::istringstream i(data);
  std::uint64_t next_tick=0;
  std::string tick_text;
  double next_dt=0;
  std::size_t n=0, s=0, count=0;
  std::string magic;
  if(!(i>>magic) || (magic!="GCGS1" && magic!="GCGS2")) return false;
  const bool has_dimensions=(magic=="GCGS2");
  if(!(i>>tick_text) || tick_text.empty() ||
     !std::all_of(tick_text.begin(),tick_text.end(),[](char c){return c>='0' && c<='9';})) return false;
  { std::istringstream tick_stream(tick_text);
    if(!(tick_stream>>next_tick) || !tick_stream.eof()) return false;
  }
  if(!(i>>next_dt>>n) || n==0 || n>MaxEntities ||
     !std::isfinite(next_dt) || next_dt<=0 || next_dt>1) return false;
  std::vector<Entity> ents(n);
  std::unordered_set<std::uint32_t> entity_ids;
  entity_ids.reserve(n);
  for(auto& e:ents){
    int grounded=0;
    if(!(i>>e.id>>e.transform.position.x>>e.transform.position.y>>e.transform.position.z
       >>e.transform.yaw)) return false;
    if(has_dimensions && !(i>>e.radius>>e.height)) return false;
    if(!(i>>e.velocity.x>>e.velocity.y>>e.velocity.z>>grounded) ||
       (grounded!=0 && grounded!=1)) return false;
    if(!std::isfinite(e.radius)||!std::isfinite(e.height)||e.radius<=0||e.height<=0) return false;
    const auto& p=e.transform.position;
    const auto& v=e.velocity;
    if(!std::isfinite(p.x)||!std::isfinite(p.y)||!std::isfinite(p.z)||
       !std::isfinite(e.transform.yaw)||!std::isfinite(v.x)||
       !std::isfinite(v.y)||!std::isfinite(v.z)) return false;
    if(!entity_ids.insert(e.id).second) return false;
    e.grounded=(grounded==1);
  }
  if(!(i>>s) || s>MaxBoxes) return false;
  std::vector<Aabb> boxes(s);
  for(auto& b:boxes){
    if(!(i>>b.min.x>>b.min.y>>b.min.z>>b.max.x>>b.max.y>>b.max.z)) return false;
    if(!std::isfinite(b.min.x)||!std::isfinite(b.min.y)||!std::isfinite(b.min.z)||
       !std::isfinite(b.max.x)||!std::isfinite(b.max.y)||!std::isfinite(b.max.z)||
       b.min.x>b.max.x||b.min.y>b.max.y||b.min.z>b.max.z) return false;
  }
  if(!(i>>count) || count>MaxInteractables) return false;
  std::vector<Interactable> items(count);
  std::unordered_set<std::uint32_t> interactable_ids;
  interactable_ids.reserve(count);
  for(auto& v:items){
    int active=0;
    if(!(i>>v.id>>v.position.x>>v.position.y>>v.position.z>>v.radius>>active) ||
       (active!=0 && active!=1)) return false;
    if(!std::isfinite(v.position.x)||!std::isfinite(v.position.y)||
       !std::isfinite(v.position.z)||!std::isfinite(v.radius)||
       v.radius<0) return false;
    if(!interactable_ids.insert(v.id).second) return false;
    v.activated=(active==1);
  }
  i>>std::ws;
  if(!i.eof()) return false;
  tick_=next_tick;
  dt_=next_dt;
  entities_=std::move(ents);
  statics_=std::move(boxes);
  interactables_=std::move(items);
  queue_.clear();
  events_.clear();
  events_.push_back({Event::Type::StateRestored,tick_,entities_.front().id,"snapshot"});
  return true;
}

const std::vector<PresentationBox>& workshop_presentation_boxes(){
  static const std::vector<PresentationBox> boxes=[] {
    std::vector<PresentationBox> out;
    out.reserve(45);
    for(int i=0;i<13;i++) {
      const double x=-3.5+i;
      out.push_back({"FloorSlab_"+std::to_string(i),Vec3(x,.012,0),Vec3(.96,.025,5.85)});
    }
    for(int i=0;i<4;i++) {
      const double x=1.0+i*1.8;
      out.push_back({"NorthFrame_"+std::to_string(i),Vec3(x,1.35,2.85),Vec3(.09,2.7,.10)});
      out.push_back({"SouthFrame_"+std::to_string(i),Vec3(x,1.35,-2.85),Vec3(.09,2.7,.10)});
    }
    for(int level=0;level<3;level++)
      out.push_back({"WorkshopShelf_"+std::to_string(level),Vec3(6.6,.55+level*.65,-2.1),Vec3(2.4,.09,.65)});
    out.push_back({"WorkbenchTop",Vec3(3.5,.96,0),Vec3(1.38,.11,1.2)});
    out.push_back({"SafetyStripe",Vec3(4.53,.10,0),Vec3(.07,.18,3.8)});
    out.push_back({"SideRailNorthTop",Vec3(3.7,2.65,2.85),Vec3(5.4,.10,.10)});
    out.push_back({"SideRailSouthTop",Vec3(3.7,2.65,-2.85),Vec3(5.4,.10,.10)});
    out.push_back({"SideRailNorthMid",Vec3(3.7,1.35,2.85),Vec3(5.4,.07,.07)});
    out.push_back({"SideRailSouthMid",Vec3(3.7,1.35,-2.85),Vec3(5.4,.07,.07)});
    out.push_back({"EndRailWestTop",Vec3(1.0,2.65,0),Vec3(.10,.10,5.7)});
    out.push_back({"EndRailEastTop",Vec3(6.4,2.65,0),Vec3(.10,.10,5.7)});
    for(int x=0;x<2;x++) {
      const double benchX=x==0 ? 2.92 : 4.08;
      for(int z=0;z<2;z++) {
        const double benchZ=z==0 ? -.48 : .48;
        out.push_back({"WorkbenchLeg_"+std::to_string(x)+"_"+std::to_string(z),Vec3(benchX,.45,benchZ),Vec3(.09,.84,.09)});
      }
    }
    out.push_back({"WorkbenchApronNorth",Vec3(3.5,.85,.48),Vec3(1.08,.12,.07)});
    out.push_back({"WorkbenchApronSouth",Vec3(3.5,.85,-.48),Vec3(1.08,.12,.07)});
    out.push_back({"WorkbenchApronWest",Vec3(2.92,.85,0),Vec3(.07,.12,.88)});
    out.push_back({"WorkbenchApronEast",Vec3(4.08,.85,0),Vec3(.07,.12,.88)});
    for(int x=0;x<2;x++) {
      const double shelfX=x==0 ? 5.45 : 7.75;
      for(int z=0;z<2;z++) {
        const double shelfZ=z==0 ? -2.40 : -1.80;
        out.push_back({"ShelfUpright_"+std::to_string(x)+"_"+std::to_string(z),Vec3(shelfX,1.20,shelfZ),Vec3(.08,1.95,.08)});
      }
    }
    out.push_back({"ShelfBackBrace",Vec3(6.6,1.20,-2.40),Vec3(2.4,.08,.08)});
    return out;
  }();
  return boxes;
}

void populate_workshop_slice(World& world){
  Entity player;
  player.id=1;
  player.transform.position=Vec3(-3,0,0);
  world.add_entity(player);
  world.add_static_box(Aabb(Vec3(WorldSliceLayout::GroundMinX,-0.1,WorldSliceLayout::GroundMinZ),
                            Vec3(WorldSliceLayout::GroundMaxX,0,WorldSliceLayout::GroundMaxZ)));
  world.add_static_box(Aabb(Vec3(WorldSliceLayout::FenceMinX,WorldSliceLayout::FenceMinY,WorldSliceLayout::FenceMinZ),
                            Vec3(WorldSliceLayout::FenceMaxX,WorldSliceLayout::FenceMaxY,WorldSliceLayout::FenceMaxZ)));
  world.add_static_box(Aabb(Vec3(WorldSliceLayout::WorkshopMinX,WorldSliceLayout::WorkshopMinY,WorldSliceLayout::WorkshopMinZ),
                            Vec3(WorldSliceLayout::WorkshopMaxX,WorldSliceLayout::WorkshopMaxY,WorldSliceLayout::WorkshopMaxZ)));
  world.add_interactable(Interactable{WorldSliceLayout::ArtifactId,
    Vec3(WorldSliceLayout::ArtifactX,WorldSliceLayout::ArtifactY,WorldSliceLayout::ArtifactZ),
    WorldSliceLayout::ArtifactRadius,false});
}

} // namespace gamecore
