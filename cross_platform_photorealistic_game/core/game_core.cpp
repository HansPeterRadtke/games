#include "game_core.hpp"
#include <algorithm>
#include <cmath>
#include <sstream>

namespace gamecore {

World::World(double fixed_dt): dt_(fixed_dt) {}
std::uint32_t World::add_entity(const Entity& e){ entities_.push_back(e); return e.id; }
void World::add_static_box(const Aabb& b){ statics_.push_back(b); }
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
  if(c.type==InputCommand::Type::Move){ p.velocity.x=c.x*3.0; p.velocity.z=c.z*3.0; }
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
  o<<tick_<<' '<<dt_<<' '<<entities_.size()<<'\n';
  for(const auto&e:entities_) o<<e.id<<' '<<e.transform.position.x<<' '<<e.transform.position.y<<' '<<e.transform.position.z<<' '<<e.transform.yaw<<' '<<e.velocity.x<<' '<<e.velocity.y<<' '<<e.velocity.z<<' '<<e.grounded<<'\n';
  o<<statics_.size()<<'\n';
  for(const auto&b:statics_) o<<b.min.x<<' '<<b.min.y<<' '<<b.min.z<<' '<<b.max.x<<' '<<b.max.y<<' '<<b.max.z<<'\n';
  return o.str();
}

bool World::load_snapshot(const std::string& data){
  std::istringstream i(data); std::size_t n=0, s=0; if(!(i>>tick_>>dt_>>n)) return false;
  std::vector<Entity> ents(n); for(auto&e:ents){ int g=0; if(!(i>>e.id>>e.transform.position.x>>e.transform.position.y>>e.transform.position.z>>e.transform.yaw>>e.velocity.x>>e.velocity.y>>e.velocity.z>>g)) return false; e.grounded=(g!=0); }
  if(!(i>>s)) return false; std::vector<Aabb> boxes(s); for(auto&b:boxes) if(!(i>>b.min.x>>b.min.y>>b.min.z>>b.max.x>>b.max.y>>b.max.z)) return false;
  entities_=std::move(ents); statics_=std::move(boxes); queue_.clear(); events_.push_back({Event::Type::StateRestored,tick_,entities_.empty()?0:entities_.front().id,"snapshot"}); return true;
}

} // namespace gamecore
