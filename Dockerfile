# syntax=docker/dockerfile:1
FROM eclipse-temurin:25-jdk AS keypad
WORKDIR /build
COPY owlcms-docker/target/docker-context/owlcms.jar .
COPY owlcms-docker/keypad/*.java ./
# Include the optional announcer keyboard mode even with a previously staged distribution.
COPY owlcms/src/main/java/app/owlcms/nui/lifting/AnnouncerContent.java ./
RUN javac -cp owlcms.jar -d classes LinuxRefereeKeypad.java AnnouncerContent.java \
    && javac -cp classes:owlcms.jar -d tests LinuxRefereeKeypadTest.java \
    && java -ea -cp tests:classes:owlcms.jar app.owlcms.monitors.LinuxRefereeKeypadTest

FROM sapmachine:25.0.5.1-jre-ubuntu

ENV OWLCMS_CONTROLPANEL=3.10.0-alpha02 \
    OWLCMS_ENABLEEMBEDDEDMQTT=true \
    OWLCMS_MQTTPORT=1883 \
    OWLCMS_MQTTWSPORT=9090

WORKDIR /maven

COPY owlcms-docker/target/docker-context/owlcms.jar /maven/owlcms.jar
COPY owlcms-docker/target/docker-context/classes/logback.xml /maven/classes/logback-test.xml
COPY --from=keypad /build/classes/ /maven/classes/

# HTTP (including /mqtt WebSocket proxy) and MQTT TCP. Keep 9090 internal.
EXPOSE 8080 1883
ENTRYPOINT ["java", "-XX:MaxRAMPercentage=75", "-cp", "/maven/classes:/maven/owlcms.jar", "app.owlcms.Main"]
